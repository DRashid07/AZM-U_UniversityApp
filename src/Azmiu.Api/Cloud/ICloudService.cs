using Azmiu.Api.Common;
using Azmiu.Shared.Dtos.Cloud;

namespace Azmiu.Api.Cloud;

/// <summary>Yüklənən fayl — axın geri sarıla bilməlidir (ilk baytlar imza üçün oxunur).</summary>
public sealed record UploadPayload(string? FileName, long Length, Stream Content);

public sealed record FileDownload(Stream Content, string FileName, string ContentType, long SizeBytes);

public interface ICloudService
{
    Task<List<CourseDto>> GetTeacherCoursesAsync(Guid teacherId, CancellationToken ct = default);

    Task<List<CourseDto>> GetStudentCoursesAsync(Guid studentId, CancellationToken ct = default);

    Task<ServiceResult<CourseDetailDto>> GetCourseAsync(Guid userId, int courseId, CancellationToken ct = default);

    Task<ServiceResult<CourseDto>> CreateCourseAsync(Guid teacherId, CreateCourseRequest request, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteCourseAsync(Guid teacherId, int courseId, CancellationToken ct = default);

    Task<ServiceResult<MaterialDto>> AddMaterialAsync(Guid teacherId, int courseId, string? title, UploadPayload file, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteMaterialAsync(Guid teacherId, int materialId, CancellationToken ct = default);

    Task<ServiceResult<AssignmentDto>> CreateAssignmentAsync(Guid teacherId, int courseId, CreateAssignmentRequest request, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteAssignmentAsync(Guid teacherId, int assignmentId, CancellationToken ct = default);

    Task<ServiceResult<List<SubmissionDto>>> GetSubmissionsAsync(Guid teacherId, int assignmentId, CancellationToken ct = default);

    Task<ServiceResult<SubmissionDto>> SubmitAsync(Guid studentId, int assignmentId, string? note, UploadPayload file, CancellationToken ct = default);

    Task<ServiceResult<bool>> WithdrawSubmissionAsync(Guid studentId, int submissionId, CancellationToken ct = default);

    Task<ServiceResult<SubmissionDto>> ReviewSubmissionAsync(Guid teacherId, int submissionId, ReviewSubmissionRequest request, CancellationToken ct = default);

    Task<ServiceResult<CourseDto>> UpdateCourseAsync(Guid teacherId, int courseId, UpdateCourseRequest request, CancellationToken ct = default);

    Task<ServiceResult<MaterialDto>> UpdateMaterialAsync(Guid teacherId, int materialId, UpdateMaterialRequest request, CancellationToken ct = default);

    /// <summary>Son tarixin uzadılması da buradandır.</summary>
    Task<ServiceResult<AssignmentDto>> UpdateAssignmentAsync(Guid teacherId, int assignmentId, CreateAssignmentRequest request, CancellationToken ct = default);

    Task<ServiceResult<FileDownload>> OpenMaterialAsync(Guid userId, int materialId, CancellationToken ct = default);

    Task<ServiceResult<FileDownload>> OpenSubmissionAsync(Guid userId, int submissionId, CancellationToken ct = default);
}
