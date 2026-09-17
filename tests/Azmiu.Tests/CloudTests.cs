using System.Net;
using System.Net.Http.Json;
using System.Text;
using Azmiu.Shared.Dtos.Academic;
using Azmiu.Shared.Dtos.Admin;
using Azmiu.Shared.Dtos.Cloud;
using Azmiu.Api.Storage;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Tests;

/// <summary>
/// Tələbə buludu: müəllim fənn açır, PDF material yükləyir, sərbəst iş tapşırığı verir;
/// tələbə materialı endirir və işini göndərir. İcazələr hər addımda yoxlanılır.
/// </summary>
public class CloudTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public CloudTests(ApiFactory factory) => _factory = factory;

    private static byte[] Pdf(string text = "sınaq") =>
        Encoding.UTF8.GetBytes("%PDF-1.7\n% AZMİU test\n" + text);

    private static byte[] Docx() => new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00, 0x21 };

    private static MultipartFormDataContent FileForm(byte[] bytes, string fileName, string field, string? value)
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", fileName);
        if (value is not null)
            form.Add(new StringContent(value), field);
        return form;
    }

    /// <summary>Uğursuz cavabda xəta mətni testin nəticəsində görünsün.</summary>
    private static async Task<T> ReadAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, $"{url} → {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private async Task<HttpClient> ClientAsync(string email, string? password = null)
    {
        var auth = await _factory.LoginAsync(_factory.CreateClient(), email, password);
        return _factory.CreateClient(auth.AccessToken);
    }

    private async Task<HttpClient> AdminClientAsync() => await ClientAsync(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private async Task<(int GroupId, string GroupCode)> FirstGroupAsync()
    {
        using var client = _factory.CreateClient();
        var faculties = await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        var group = faculties!.SelectMany(f => f.Groups).First();
        return (group.Id, group.Code);
    }

    private async Task<CourseDto> CreateCourseAsync(HttpClient teacher, int groupId, string? subject = null)
    {
        using var response = await teacher.PostAsJsonAsync("/api/cloud/courses", new CreateCourseRequest
        {
            Subject = subject ?? "Fənn " + Guid.NewGuid().ToString("N")[..6],
            GroupId = groupId
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CourseDto>())!;
    }

    private async Task<AssignmentDto> CreateAssignmentAsync(HttpClient teacher, int courseId, DateTime? dueAt = null)
    {
        using var response = await teacher.PostAsJsonAsync($"/api/cloud/courses/{courseId}/assignments", new CreateAssignmentRequest
        {
            Title = "Sərbəst iş " + Guid.NewGuid().ToString("N")[..4],
            Description = "Beton siniflərini müqayisə edin.",
            DueAt = dueAt ?? DateTime.UtcNow.AddDays(7)
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AssignmentDto>())!;
    }

    [Fact]
    public async Task Teacher_UploadsPdf_StudentOfGroupSeesAndDownloadsIt()
    {
        var (groupId, groupCode) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));

        var course = await CreateCourseAsync(teacher, groupId);
        Assert.Equal(groupCode, course.GroupCode);

        using var form = FileForm(Pdf(), "muhazire-3.pdf", "title", "3-cü mühazirə");
        using var upload = await teacher.PostAsync($"/api/cloud/courses/{course.Id}/materials", form);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var material = (await upload.Content.ReadFromJsonAsync<MaterialDto>())!;
        Assert.Equal("3-cü mühazirə", material.Title);
        Assert.Equal("muhazire-3.pdf", material.FileName);

        var detail = await ReadAsync<CourseDetailDto>(student, $"/api/cloud/courses/{course.Id}");
        Assert.Single(detail!.Materials);

        using var download = await student.GetAsync($"/api/cloud/materials/{material.Id}/file");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);
        Assert.StartsWith("%PDF", Encoding.UTF8.GetString(await download.Content.ReadAsByteArrayAsync()));
    }

    /// <summary>Başqa qrupun tələbəsi nə fənni, nə də faylı görür — cavab 404-dür (403 fənnin varlığını bildirərdi).</summary>
    [Fact]
    public async Task StudentOfAnotherGroup_GetsNotFound()
    {
        using var client = _factory.CreateClient();
        var faculties = await client.GetFromJsonAsync<List<FacultyDto>>("/api/academic/faculties");
        var groups = faculties!.SelectMany(f => f.Groups).Take(2).ToList();

        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var outsider = await ClientAsync(await _factory.CreateStudentAsync(groups[1].Id));

        var course = await CreateCourseAsync(teacher, groups[0].Id);
        using var form = FileForm(Pdf(), "qapali.pdf", "title", "Qapalı");
        using var upload = await teacher.PostAsync($"/api/cloud/courses/{course.Id}/materials", form);
        var material = (await upload.Content.ReadFromJsonAsync<MaterialDto>())!;

        using var detail = await outsider.GetAsync($"/api/cloud/courses/{course.Id}");
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);

        using var download = await outsider.GetAsync($"/api/cloud/materials/{material.Id}/file");
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);

        var visible = await outsider.GetFromJsonAsync<List<CourseDto>>("/api/cloud/courses");
        Assert.DoesNotContain(visible!, c => c.Id == course.Id);
    }

    [Fact]
    public async Task Student_SubmitsWork_TeacherReviewsIt()
    {
        var (groupId, _) = await FirstGroupAsync();
        var studentEmail = await _factory.CreateStudentAsync(groupId);
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(studentEmail);

        var course = await CreateCourseAsync(teacher, groupId);
        var assignment = await CreateAssignmentAsync(teacher, course.Id);

        using var form = FileForm(Docx(), "serbest-is.docx", "note", "Birinci variant");
        using var submit = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", form);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        var submission = (await submit.Content.ReadFromJsonAsync<SubmissionDto>())!;
        Assert.Equal("serbest-is.docx", submission.FileName);
        Assert.Equal("Birinci variant", submission.Note);

        var inbox = await teacher.GetFromJsonAsync<List<SubmissionDto>>($"/api/cloud/assignments/{assignment.Id}/submissions");
        Assert.Single(inbox!);
        Assert.False(inbox![0].IsReviewed);

        using var review = await teacher.PostAsJsonAsync($"/api/cloud/submissions/{submission.Id}/review",
            new ReviewSubmissionRequest { Score = 9, Feedback = "Yaxşı işdir." });
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        var reviewed = (await review.Content.ReadFromJsonAsync<SubmissionDto>())!;
        Assert.True(reviewed.IsReviewed);
        Assert.Equal(9, reviewed.Score);

        // Tələbə öz işinin nəticəsini fənnin görünüşündə görür.
        var detail = await ReadAsync<CourseDetailDto>(student, $"/api/cloud/courses/{course.Id}");
        var mine = detail!.Assignments.Single(a => a.Id == assignment.Id).MySubmission;
        Assert.NotNull(mine);
        Assert.Equal(9, mine!.Score);
        Assert.Equal("Yaxşı işdir.", mine.Feedback);

        // Yoxlanılmış işin üstündən yenisi göndərilmir.
        using var again = FileForm(Docx(), "yeni.docx", "note", null);
        using var rejected = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", again);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
    }

    [Fact]
    public async Task Resubmission_ReplacesPreviousFile()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));

        var course = await CreateCourseAsync(teacher, groupId);
        var assignment = await CreateAssignmentAsync(teacher, course.Id);

        using var first = FileForm(Pdf("birinci"), "ilk.pdf", "note", null);
        using var firstResponse = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", first);
        var firstSubmission = (await firstResponse.Content.ReadFromJsonAsync<SubmissionDto>())!;

        using var second = FileForm(Pdf("ikinci"), "duzeliş.pdf", "note", "Düzəliş etdim");
        using var secondResponse = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", second);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var secondSubmission = (await secondResponse.Content.ReadFromJsonAsync<SubmissionDto>())!;

        Assert.Equal(firstSubmission.Id, secondSubmission.Id);

        var inbox = await teacher.GetFromJsonAsync<List<SubmissionDto>>($"/api/cloud/assignments/{assignment.Id}/submissions");
        Assert.Single(inbox!);

        using var download = await teacher.GetAsync($"/api/cloud/submissions/{secondSubmission.Id}/file");
        Assert.Contains("ikinci", Encoding.UTF8.GetString(await download.Content.ReadAsByteArrayAsync()));
    }

    [Fact]
    public async Task AfterDueDate_SubmissionAndWithdrawAreRejected()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));

        var course = await CreateCourseAsync(teacher, groupId);
        var assignment = await CreateAssignmentAsync(teacher, course.Id);

        using var inTime = FileForm(Pdf(), "vaxtinda.pdf", "note", null);
        using var accepted = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", inTime);
        var submission = (await accepted.Content.ReadFromJsonAsync<SubmissionDto>())!;

        // Son tarixi keçmişə çəkirik — vaxtı gözləmədən bağlanmış tapşırığı yoxlamaq üçün.
        await _factory.WithDbAsync(async db =>
        {
            var entity = await db.Assignments.FirstAsync(a => a.Id == assignment.Id);
            entity.DueAt = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        });

        using var late = FileForm(Pdf(), "gec.pdf", "note", null);
        using var rejected = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", late);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Contains("Son tarix", await ApiError.ReadAsync(rejected));

        using var withdraw = await student.DeleteAsync($"/api/cloud/submissions/{submission.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, withdraw.StatusCode);
    }

    [Fact]
    public async Task Withdraw_BeforeDeadline_RemovesSubmission()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));

        var course = await CreateCourseAsync(teacher, groupId);
        var assignment = await CreateAssignmentAsync(teacher, course.Id);

        using var form = FileForm(Pdf(), "is.pdf", "note", null);
        using var submitted = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", form);
        var submission = (await submitted.Content.ReadFromJsonAsync<SubmissionDto>())!;

        using var withdraw = await student.DeleteAsync($"/api/cloud/submissions/{submission.Id}");
        Assert.Equal(HttpStatusCode.OK, withdraw.StatusCode);

        var inbox = await teacher.GetFromJsonAsync<List<SubmissionDto>>($"/api/cloud/assignments/{assignment.Id}/submissions");
        Assert.Empty(inbox!);

        using var download = await teacher.GetAsync($"/api/cloud/submissions/{submission.Id}/file");
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
    }

    /// <summary>Sərbəst işi yalnız sahibi və fənnin müəllimi görür — qrup yoldaşı da yox.</summary>
    [Fact]
    public async Task Submission_IsPrivateToOwnerAndTeacher()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));
        using var classmate = await ClientAsync(await _factory.CreateStudentAsync(groupId));
        using var otherTeacher = await ClientAsync(await _factory.CreateTeacherAsync());

        var course = await CreateCourseAsync(teacher, groupId);
        var assignment = await CreateAssignmentAsync(teacher, course.Id);

        using var form = FileForm(Pdf(), "mexfi.pdf", "note", null);
        using var submitted = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", form);
        var submission = (await submitted.Content.ReadFromJsonAsync<SubmissionDto>())!;

        using var ownerDownload = await student.GetAsync($"/api/cloud/submissions/{submission.Id}/file");
        Assert.Equal(HttpStatusCode.OK, ownerDownload.StatusCode);

        using var teacherDownload = await teacher.GetAsync($"/api/cloud/submissions/{submission.Id}/file");
        Assert.Equal(HttpStatusCode.OK, teacherDownload.StatusCode);

        using var classmateDownload = await classmate.GetAsync($"/api/cloud/submissions/{submission.Id}/file");
        Assert.Equal(HttpStatusCode.NotFound, classmateDownload.StatusCode);

        using var otherInbox = await otherTeacher.GetAsync($"/api/cloud/assignments/{assignment.Id}/submissions");
        Assert.Equal(HttpStatusCode.Forbidden, otherInbox.StatusCode);
    }

    [Fact]
    public async Task Material_MustBeRealPdf()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        var course = await CreateCourseAsync(teacher, groupId);

        // Uzantısı dəyişdirilmiş fayl: adı .pdf-dir, içindəkilər isə yox.
        using var disguised = FileForm(Encoding.UTF8.GetBytes("MZ bu icra faylıdır"), "zerersiz.pdf", "title", null);
        using var signatureFail = await teacher.PostAsync($"/api/cloud/courses/{course.Id}/materials", disguised);
        Assert.Equal(HttpStatusCode.BadRequest, signatureFail.StatusCode);
        Assert.Contains("uzantısına uyğun", await ApiError.ReadAsync(signatureFail));

        using var wrongExtension = FileForm(Docx(), "qeyd.docx", "title", null);
        using var extensionFail = await teacher.PostAsync($"/api/cloud/courses/{course.Id}/materials", wrongExtension);
        Assert.Equal(HttpStatusCode.BadRequest, extensionFail.StatusCode);
    }

    [Fact]
    public async Task Course_BelongsToItsTeacherOnly()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var otherTeacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));

        var course = await CreateCourseAsync(teacher, groupId);

        using var foreignUpload = await otherTeacher.PostAsync($"/api/cloud/courses/{course.Id}/materials",
            FileForm(Pdf(), "kenar.pdf", "title", null));
        Assert.Equal(HttpStatusCode.Forbidden, foreignUpload.StatusCode);

        using var foreignDelete = await otherTeacher.DeleteAsync($"/api/cloud/courses/{course.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, foreignDelete.StatusCode);

        // Tələbə ümumiyyətlə fənn aça bilmir.
        using var studentCreate = await student.PostAsJsonAsync("/api/cloud/courses",
            new CreateCourseRequest { Subject = "İcazəsiz fənn", GroupId = groupId });
        Assert.Equal(HttpStatusCode.Forbidden, studentCreate.StatusCode);
    }

    [Fact]
    public async Task DuplicateCourse_ForSameTeacherAndGroup_IsRejected()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());

        var course = await CreateCourseAsync(teacher, groupId, "Geodeziya");

        using var duplicate = await teacher.PostAsJsonAsync("/api/cloud/courses",
            new CreateCourseRequest { Subject = "geodeziya", GroupId = groupId });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        using var cleanup = await teacher.DeleteAsync($"/api/cloud/courses/{course.Id}");
        Assert.Equal(HttpStatusCode.OK, cleanup.StatusCode);
    }

    [Fact]
    public async Task Assignment_RequiresFutureDueDate()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        var course = await CreateCourseAsync(teacher, groupId);

        using var past = await teacher.PostAsJsonAsync($"/api/cloud/courses/{course.Id}/assignments",
            new CreateAssignmentRequest { Title = "Keçmiş tapşırıq", DueAt = DateTime.UtcNow.AddHours(-1) });
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
    }

    /// <summary>Fənn silinəndə materiallar, tapşırıqlar və işlər də gedir.</summary>
    [Fact]
    public async Task DeletingCourse_RemovesMaterialsAndSubmissions()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));

        var course = await CreateCourseAsync(teacher, groupId);
        using var upload = await teacher.PostAsync($"/api/cloud/courses/{course.Id}/materials",
            FileForm(Pdf(), "silinecek.pdf", "title", null));
        var material = (await upload.Content.ReadFromJsonAsync<MaterialDto>())!;

        var assignment = await CreateAssignmentAsync(teacher, course.Id);
        using var submitted = await student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions",
            FileForm(Pdf(), "is.pdf", "note", null));
        var submission = (await submitted.Content.ReadFromJsonAsync<SubmissionDto>())!;

        using var deleted = await teacher.DeleteAsync($"/api/cloud/courses/{course.Id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);

        using var materialGone = await teacher.GetAsync($"/api/cloud/materials/{material.Id}/file");
        Assert.Equal(HttpStatusCode.NotFound, materialGone.StatusCode);

        using var submissionGone = await teacher.GetAsync($"/api/cloud/submissions/{submission.Id}/file");
        Assert.Equal(HttpStatusCode.NotFound, submissionGone.StatusCode);
    }

    /// <summary>Düymə iki dəfə basılanda ikinci sorğu 500 yox, aydın xəta almalıdır (unikal indeks).</summary>
    [Fact]
    public async Task TwoSimultaneousSubmissions_DoNotFail()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var teacher = await ClientAsync(await _factory.CreateTeacherAsync());
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));

        var course = await CreateCourseAsync(teacher, groupId);
        var assignment = await CreateAssignmentAsync(teacher, course.Id);

        using var first = FileForm(Pdf("bir"), "bir.pdf", "note", null);
        using var second = FileForm(Pdf("iki"), "iki.pdf", "note", null);

        var responses = await Task.WhenAll(
            student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", first),
            student.PostAsync($"/api/cloud/assignments/{assignment.Id}/submissions", second));

        foreach (var response in responses)
        {
            Assert.True(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest,
                $"Gözlənilməz status: {(int)response.StatusCode} — {await response.Content.ReadAsStringAsync()}");
            response.Dispose();
        }

        var inbox = await teacher.GetFromJsonAsync<List<SubmissionDto>>($"/api/cloud/assignments/{assignment.Id}/submissions");
        Assert.Single(inbox!);
    }

    [Fact]
    public async Task Cloud_RequiresAuthentication()
    {
        using var anonymous = _factory.CreateClient();

        using var courses = await anonymous.GetAsync("/api/cloud/courses");
        Assert.Equal(HttpStatusCode.Unauthorized, courses.StatusCode);
    }

    // --- Müəllim hesabları (admin) -----------------------------------------

    [Fact]
    public async Task Admin_CreatesTeacher_AndInviteEmailIsSent()
    {
        using var admin = await AdminClientAsync();
        var email = $"yeni_muellim_{Guid.NewGuid():N}@test.azmiu";

        using var created = await admin.PostAsJsonAsync("/api/admin/teachers",
            new CreateTeacherRequest { FullName = "Aygün Məmmədova", Email = email });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var teacher = (await created.Content.ReadFromJsonAsync<TeacherDto>())!;
        Assert.False(teacher.HasPassword);

        var invite = await _factory.Emails.WaitForAsync(email, "müəllim hesabınız");
        Assert.NotNull(invite);
        Assert.Contains("forgot-password", invite!.Body);

        var teachers = await admin.GetFromJsonAsync<List<TeacherDto>>("/api/admin/teachers");
        Assert.Contains(teachers!, t => t.Id == teacher.Id && !t.HasPassword);

        using var duplicate = await admin.PostAsJsonAsync("/api/admin/teachers",
            new CreateTeacherRequest { FullName = "Təkrar Hesab", Email = email });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        using var deleted = await admin.DeleteAsync($"/api/admin/teachers/{teacher.Id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
    }

    [Fact]
    public async Task TeacherWithCourses_IsNotDeleted()
    {
        var (groupId, _) = await FirstGroupAsync();
        var teacherEmail = await _factory.CreateTeacherAsync();
        using var teacher = await ClientAsync(teacherEmail);
        using var admin = await AdminClientAsync();

        var course = await CreateCourseAsync(teacher, groupId);
        var teachers = await admin.GetFromJsonAsync<List<TeacherDto>>("/api/admin/teachers");
        var row = teachers!.Single(t => t.Email.Equals(teacherEmail, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, row.CourseCount);

        using var blocked = await admin.DeleteAsync($"/api/admin/teachers/{row.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Contains("fənni var", await ApiError.ReadAsync(blocked));

        using var cleanup = await teacher.DeleteAsync($"/api/cloud/courses/{course.Id}");
        Assert.Equal(HttpStatusCode.OK, cleanup.StatusCode);

        using var deleted = await admin.DeleteAsync($"/api/admin/teachers/{row.Id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
    }

    [Fact]
    public async Task TeacherEndpoints_AreClosedToStudentsAndAdmins()
    {
        var (groupId, _) = await FirstGroupAsync();
        using var student = await ClientAsync(await _factory.CreateStudentAsync(groupId));
        using var admin = await AdminClientAsync();

        using var studentTeachers = await student.GetAsync("/api/admin/teachers");
        Assert.Equal(HttpStatusCode.Forbidden, studentTeachers.StatusCode);

        // Admin müəllim deyil: fənn aça bilmir (bulud tədris prosesinindir).
        using var adminCourse = await admin.PostAsJsonAsync("/api/cloud/courses",
            new CreateCourseRequest { Subject = "Admin fənni", GroupId = groupId });
        Assert.Equal(HttpStatusCode.Forbidden, adminCourse.StatusCode);
    }
}

/// <summary>Fayl qaydaları: uzantı, ölçü və imza yoxlaması (şəbəkəsiz, birbaşa).</summary>
public class UploadRulesTests
{
    private static readonly byte[] PdfHead = { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37 };
    private static readonly byte[] ZipHead = { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00 };

    [Fact]
    public void Pdf_IsAccepted_AndContentTypeComesFromExtension()
    {
        var check = UploadRules.Validate("ders.pdf", 1024, PdfHead, CloudLimits.MaterialExtensions, CloudLimits.MaterialMaxBytes);

        Assert.True(check.Succeeded);
        Assert.Equal(".pdf", check.Extension);
        Assert.Equal("application/pdf", check.ContentType);
    }

    [Fact]
    public void OversizedFile_IsRejected()
    {
        var check = UploadRules.Validate("ders.pdf", CloudLimits.MaterialMaxBytes + 1, PdfHead,
            CloudLimits.MaterialExtensions, CloudLimits.MaterialMaxBytes);

        Assert.False(check.Succeeded);
        Assert.Contains("həddini aşır", check.Error);
    }

    [Fact]
    public void DocxSignature_IsZipContainer()
    {
        Assert.True(UploadRules.Validate("is.docx", 512, ZipHead, CloudLimits.SubmissionExtensions, CloudLimits.SubmissionMaxBytes).Succeeded);
        Assert.False(UploadRules.Validate("is.docx", 512, PdfHead, CloudLimits.SubmissionExtensions, CloudLimits.SubmissionMaxBytes).Succeeded);
    }

    /// <summary>Fayl adındakı yol hissələri atılır — anbarda ad təsadüfi olsa da, göstərilən ad da təhlükəsizdir.</summary>
    [Theory]
    [InlineData("../../etc/passwd.pdf", "passwd.pdf")]
    [InlineData("C:\\Users\\test\\ders.pdf", "ders.pdf")]
    [InlineData("hesabat:1.pdf", "hesabat_1.pdf")]
    public void FileName_IsSanitized(string input, string expected) =>
        Assert.Equal(expected, UploadRules.SafeFileName(input));

    /// <summary>Çox uzun ad kəsilir — uzantının özü hədddən uzun olsa belə istisna atılmır.</summary>
    [Theory]
    [InlineData(300, ".pdf")]
    [InlineData(10, ".pdfffffffffffffffffffffff")]
    public void VeryLongFileName_IsTruncatedWithoutThrowing(int nameLength, string extension)
    {
        var input = new string('a', nameLength) + extension + new string('b', 250);

        var safe = UploadRules.SafeFileName(input);

        Assert.NotNull(safe);
        Assert.True(safe!.Length <= 200, $"Ad {safe.Length} simvoldur");
    }

    [Fact]
    public void EmptyFile_IsRejected() =>
        Assert.False(UploadRules.Validate("bos.pdf", 0, PdfHead, CloudLimits.MaterialExtensions, CloudLimits.MaterialMaxBytes).Succeeded);
}
