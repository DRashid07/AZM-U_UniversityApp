using System.Globalization;
using Azmiu.Shared;
using Azmiu.Shared.Academic;
using Azmiu.Shared.Enums;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace Azmiu.Api.Schedule;

/// <summary>PDF-in başlığı: kimin cədvəli və hansı semestr.</summary>
public sealed record SchedulePdfHeading(string Title, string Subtitle, string Semester);

/// <summary>
/// Cədvəlin PDF-i: A4 albom, sətirlər paralar, sütunlar günlərdir. Üst və alt həftə birlikdə çap olunanda
/// yalnız bir həftədə keçirilən dərs nişanla göstərilir.
/// </summary>
public static class SchedulePdfWriter
{
    private const string Font = "Onest";

    private static readonly Color Navy = Color.FromRgb(0x1C, 0x43, 0x85);
    private static readonly Color Ink = Color.FromRgb(0x1B, 0x23, 0x33);
    private static readonly Color Muted = Color.FromRgb(0x5B, 0x65, 0x78);
    private static readonly Color Line = Color.FromRgb(0xD5, 0xDB, 0xE5);
    private static readonly Color Band = Color.FromRgb(0xF3, 0xF6, 0xFA);
    private static readonly Color Orange = Color.FromRgb(0xB4, 0x62, 0x00);

    private static readonly CultureInfo Az = CultureInfo.GetCultureInfo("az-Latn-AZ");

    static SchedulePdfWriter() => EmbeddedFonts.Register();

    public static byte[] Build(SchedulePdfHeading heading, IReadOnlyList<CalendarLesson> lessons, WeekType week, DateTime generatedUtc)
    {
        var visible = lessons.Where(l => SemesterCalendar.OccursIn(l.Lesson.WeekType, week)).ToList();

        var document = new Document();
        document.Info.Title = heading.Title;
        document.Info.Author = "AZMİU tələbə portalı";

        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = Font;
        normal.Font.Size = 8.5;
        normal.Font.Color = Ink;

        var section = document.AddSection();
        var setup = document.DefaultPageSetup.Clone();
        setup.PageFormat = PageFormat.A4;
        setup.Orientation = Orientation.Landscape;
        setup.TopMargin = Unit.FromCentimeter(1.2);
        setup.BottomMargin = Unit.FromCentimeter(1.4);
        setup.LeftMargin = Unit.FromCentimeter(1.2);
        setup.RightMargin = Unit.FromCentimeter(1.2);
        setup.FooterDistance = Unit.FromCentimeter(0.6);
        section.PageSetup = setup;

        var title = section.AddParagraph();
        title.Format.Font.Size = 16;
        title.Format.Font.Bold = true;
        title.Format.Font.Color = Navy;
        title.AddText(heading.Title);

        var subtitle = section.AddParagraph();
        subtitle.Format.SpaceBefore = Unit.FromPoint(2);
        subtitle.Format.Font.Size = 9.5;
        subtitle.Format.Font.Color = Muted;
        subtitle.AddText($"{heading.Subtitle} · {heading.Semester} · {WeekLabel(week)}");
        subtitle.Format.SpaceAfter = Unit.FromCentimeter(0.35);

        var days = Enumerable.Range(1, 5).ToList();
        if (visible.Any(l => l.Lesson.DayOfWeek == 6))
            days.Add(6);

        if (visible.Count == 0)
        {
            var empty = section.AddParagraph("Bu cədvəldə dərs yoxdur.");
            empty.Format.Font.Color = Muted;
        }
        else
        {
            AddGrid(section, visible, days, week);
        }

        var legend = section.AddParagraph();
        legend.Format.SpaceBefore = Unit.FromCentimeter(0.3);
        legend.Format.Font.Size = 7.5;
        legend.Format.Font.Color = Muted;
        legend.AddText(week == WeekType.Both
            ? "«Üst» və «Alt» nişanlı dərslər yalnız həmin həftədə keçirilir; nişansız dərslər hər həftədir."
            : $"Yalnız {WeekLabel(week).ToLower(Az)} dərsləri göstərilir.");

        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Font.Size = 7.5;
        footer.Format.Font.Color = Muted;
        footer.AddText($"AZMİU tələbə portalı · {generatedUtc.ToAz():dd.MM.yyyy HH:mm} tarixinə olan cədvəl · səhifə ");
        footer.AddPageField();
        footer.AddText(" / ");
        footer.AddNumPagesField();

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();

        using var output = new MemoryStream();
        renderer.PdfDocument.Save(output, false);
        return output.ToArray();
    }

    private static void AddGrid(Section section, List<CalendarLesson> lessons, List<int> days, WeekType week)
    {
        const double usable = 27.3;
        const double firstColumn = 2.3;
        var dayWidth = (usable - firstColumn) / days.Count;

        var table = section.AddTable();
        table.Borders.Color = Line;
        table.Borders.Width = 0.5;
        table.LeftPadding = Unit.FromPoint(4);
        table.RightPadding = Unit.FromPoint(4);
        table.TopPadding = Unit.FromPoint(3);
        table.BottomPadding = Unit.FromPoint(3);

        table.AddColumn(Unit.FromCentimeter(firstColumn));
        foreach (var _ in days)
            table.AddColumn(Unit.FromCentimeter(dayWidth));

        var header = table.AddRow();
        header.HeadingFormat = true;
        header.Shading.Color = Navy;
        header.Format.Font.Color = Colors.White;
        header.Format.Font.Bold = true;
        header.Format.Font.Size = 9;
        header.Cells[0].AddParagraph("Para");
        for (var i = 0; i < days.Count; i++)
            header.Cells[i + 1].AddParagraph(SemesterCalendar.DayName(days[i]));

        var pairs = lessons.Select(l => l.Lesson.PairNumber).Distinct().Order().ToList();
        var first = pairs.First();
        var last = pairs.Last();
        for (var pair = first; pair <= last; pair++)
        {
            var row = table.AddRow();
            // Bir paranın dərsləri səhifələr arasında bölünməsin.
            row.KeepWith = 0;
            if ((pair - first) % 2 == 1)
                row.Shading.Color = Band;

            var bell = SemesterCalendar.BellFor(pair);
            var label = row.Cells[0].AddParagraph();
            label.AddFormattedText(Labels.Ordinal(pair) + " para", TextFormat.Bold);
            var time = row.Cells[0].AddParagraph($"{bell.Start:HH\\:mm}–{bell.End:HH\\:mm}");
            time.Format.Font.Color = Muted;
            time.Format.Font.Size = 7.5;

            for (var i = 0; i < days.Count; i++)
            {
                var cell = row.Cells[i + 1];
                var items = lessons
                    .Where(l => l.Lesson.DayOfWeek == days[i] && l.Lesson.PairNumber == pair)
                    .OrderBy(l => l.Lesson.WeekType)
                    .ThenBy(l => l.Lesson.StartTime)
                    .ToList();

                for (var n = 0; n < items.Count; n++)
                    AddLesson(cell, items[n], week, bell, separated: n > 0);
            }
        }
    }

    private static void AddLesson(Cell cell, CalendarLesson item, WeekType week, (TimeOnly Start, TimeOnly End) bell, bool separated)
    {
        var lesson = item.Lesson;

        var subject = cell.AddParagraph();
        if (separated)
        {
            subject.Format.SpaceBefore = Unit.FromPoint(4);
            subject.Format.Borders.Top.Color = Line;
            subject.Format.Borders.Top.Width = 0.5;
            subject.Format.Borders.DistanceFromTop = Unit.FromPoint(3);
        }

        if (week == WeekType.Both && lesson.WeekType != WeekType.Both)
        {
            var tag = subject.AddFormattedText((lesson.WeekType == WeekType.Upper ? "Üst" : "Alt") + " · ", TextFormat.Bold);
            tag.Color = Orange;
        }
        subject.AddFormattedText(lesson.Subject, TextFormat.Bold);

        var details = new List<string> { Labels.Lesson(lesson.LessonType) };
        if (!string.IsNullOrWhiteSpace(lesson.Room))
            details.Add(lesson.Room);
        if (lesson.StartTime != bell.Start || lesson.EndTime != bell.End)
            details.Add($"{lesson.StartTime:HH\\:mm}–{lesson.EndTime:HH\\:mm}");
        Muted7(cell.AddParagraph(string.Join(" · ", details)));

        if (item.Groups.Count > 0)
            Muted7(cell.AddParagraph((item.Groups.Count > 1 ? "Qruplar: " : "Qrup: ") + string.Join(", ", item.Groups)));
        else if (!string.IsNullOrWhiteSpace(lesson.Teacher))
            Muted7(cell.AddParagraph(lesson.Teacher));
    }

    private static void Muted7(Paragraph paragraph)
    {
        paragraph.Format.Font.Size = 7.5;
        paragraph.Format.Font.Color = Muted;
    }

    private static string WeekLabel(WeekType week) => week switch
    {
        WeekType.Upper => "Üst həftə",
        WeekType.Lower => "Alt həftə",
        _ => "Üst və alt həftə"
    };

    /// <summary>
    /// PDFsharp sistem şriftlərinə baxmır (Linux konteynerində onlar yoxdur): hər ailə adı layihəyə daxil
    /// edilmiş Onest şriftinə yönləndirilir. Qlobal ayardır — bir dəfə təyin olunur.
    /// </summary>
    private sealed class EmbeddedFonts : IFontResolver
    {
        private const string Regular = "Onest-Regular";
        private const string Bold = "Onest-Bold";
        private static readonly object Gate = new();

        public static void Register()
        {
            lock (Gate)
            {
                GlobalFontSettings.FontResolver ??= new EmbeddedFonts();
            }
        }

        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            new(isBold ? Bold : Regular, false, isItalic);

        public byte[] GetFont(string faceName)
        {
            using var stream = typeof(SchedulePdfWriter).Assembly.GetManifestResourceStream($"Azmiu.Fonts.{faceName}.ttf")
                ?? throw new InvalidOperationException($"PDF şrifti tapılmadı: {faceName}.");
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
