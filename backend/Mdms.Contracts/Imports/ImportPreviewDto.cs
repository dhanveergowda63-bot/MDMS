namespace Mdms.Contracts.Imports;

/// <summary>
/// POST /api/v1/imports/{customers|meters}/preview (zone admin): what the file would do, nothing saved.
/// Also the 422 body of a commit that was refused because the file has errors.
/// </summary>
public sealed record ImportPreviewDto
{
    /// <summary>"customers" or "meters".</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>The columns the file must have, in template order.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>Problems with the file as a whole: empty, too large, missing columns.</summary>
    public IReadOnlyList<string> FileErrors { get; init; } = [];

    public IReadOnlyList<ImportRowDto> Rows { get; init; } = [];

    public int TotalRows => Rows.Count;
    public int ValidRows => Rows.Count(r => r.Errors.Count == 0);

    /// <summary>True when the commit would save every row (all or nothing).</summary>
    public bool CanCommit => FileErrors.Count == 0 && Rows.Count > 0 && Rows.All(r => r.Errors.Count == 0);
}

/// <summary>One data row of the file; Line is the line number in the file (the header is line 1).</summary>
public sealed record ImportRowDto
{
    public int Line { get; init; }
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<ImportErrorDto> Errors { get; init; } = [];
}

/// <summary>Column is null when the problem is not about one cell (e.g. a duplicate row).</summary>
public sealed record ImportErrorDto
{
    public string? Column { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>POST /api/v1/imports/{customers|meters}: 200 when every row was saved.</summary>
public sealed record ImportResultDto
{
    public string Kind { get; init; } = string.Empty;
    public int Created { get; init; }
}
