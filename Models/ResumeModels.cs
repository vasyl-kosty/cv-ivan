namespace StyledTextToPdf.Models;

public sealed class ResumeDocument
{
    public string Name { get; set; } = string.Empty;
    public string Headline { get; set; } = string.Empty;
    public List<ContactPart> ContactParts { get; set; } = [];
    public List<ResumeSection> Sections { get; set; } = [];

    public bool IsValid => !string.IsNullOrWhiteSpace(Name) && Sections.Count > 0;
}

public sealed class ContactPart
{
    public string Text { get; set; } = string.Empty;
    public bool IsLink { get; set; }
}

public sealed class ResumeSection
{
    public string Title { get; set; } = string.Empty;
    public List<ResumeBlock> Blocks { get; set; } = [];
}

public abstract class ResumeBlock;

public sealed class ParagraphBlock : ResumeBlock
{
    public List<InlineRun> Runs { get; set; } = [];
}

public sealed class SkillBlock : ResumeBlock
{
    public string Category { get; set; } = string.Empty;
    public List<InlineRun> DetailRuns { get; set; } = [];
}

public sealed class JobBlock : ResumeBlock
{
    public string Company { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Dates { get; set; } = string.Empty;
    public List<List<InlineRun>> Bullets { get; set; } = [];
}

public sealed class EducationBlock : ResumeBlock
{
    public string Degree { get; set; } = string.Empty;
    public string School { get; set; } = string.Empty;
    public string Dates { get; set; } = string.Empty;
}

public sealed class InlineRun
{
    public string Text { get; set; } = string.Empty;
    public bool Bold { get; set; }
}
