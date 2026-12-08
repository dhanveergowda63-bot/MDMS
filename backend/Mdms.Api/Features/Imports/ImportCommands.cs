using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Mdms.Api.Features.AuditLogs;
using Mdms.Contracts.Imports;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.PasswordReset;
using Mdms.Security.CurrentUser;
using Mdms.Security.Passwords;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Imports;

/// <summary>
/// CSV import of customers and meters for a zone admin, into the caller's zone only (from the token,
/// never the file). Preview checks every row and saves nothing. Commit checks again and saves all rows
/// in one transaction, or none: one bad row and nothing changes.
/// </summary>
public sealed class ImportCommands(
    MdmsDbContext db,
    ICurrentUser user,
    IPasswordHasher hasher,
    AuditWriter audit,
    IServiceProvider services,
    ILogger<ImportCommands> logger,
    TimeProvider clock)
{
    public const int MaxRows = 500;
    public const long MaxBytes = 1_048_576;

    public static readonly string[] CustomerColumns = ["name", "email", "phone"];
    public static readonly string[] MeterColumns = ["meterNumber", "ownerEmail", "address", "tariffCategory", "installedDate"];
    // Optional meter columns: both or neither, like the meter form.
    private static readonly string[] MeterOptionalColumns = ["latitude", "longitude"];

    /// <summary>Outcome of a commit: Result when saved, otherwise Preview (row errors) or Conflict.</summary>
    public sealed record CommitOutcome(ImportResultDto? Result, ImportPreviewDto? Preview, string? Conflict);

    // ---- customers ----

    public async Task<ImportPreviewDto> PreviewCustomersAsync(string text, CancellationToken ct) =>
        (await CheckCustomersAsync(text, ct)).Preview;

    public async Task<CommitOutcome> CommitCustomersAsync(string text, CancellationToken ct)
    {
        var (preview, rows) = await CheckCustomersAsync(text, ct);
        if (!preview.CanCommit) return new(null, preview, null);

        int zoneId = user.RequireZoneId();
        var created = rows.Select(r =>
        {
            var hash = hasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            return new User
            {
                Name = r.Name.Trim(),
                Email = r.Email.Trim().ToLowerInvariant(),
                Phone = r.Phone.Trim(),
                Role = RoleValues.Customer,
                ZoneId = zoneId,
                Status = ActiveStatus.Active,
                PasswordHash = hash.Hash,
                Salt = hash.Salt,
                KdfIterations = hash.Iterations,
            };
        }).ToList();

        string? conflict = await SaveAllAsync(async () =>
        {
            db.Users.AddRange(created);
            await db.SaveChangesAsync(ct);
            // After the first save: the audit entries need the new user ids.
            foreach (var c in created) audit.Add("Add customer (CSV import)", "User", c.UserId, zoneId);
            audit.Add($"Import customers ({created.Count})", "Import", null, zoneId);
            await db.SaveChangesAsync(ct);
        }, ct);
        if (conflict is not null) return new(null, null, conflict);

        // After the commit: each new customer sets a password from the emailed link.
        foreach (var c in created) await SendSetupEmailAsync(c.Email, ct);
        return new(new ImportResultDto { Kind = "customers", Created = created.Count }, null, null);
    }

    private async Task<(ImportPreviewDto Preview, List<CreateCustomerRequest> Rows)> CheckCustomersAsync(string text, CancellationToken ct)
    {
        var (fileErrors, records) = ReadTable(text, CustomerColumns, []);
        var rows = new List<ImportRowDto>();
        var requests = new List<CreateCustomerRequest>();
        if (fileErrors.Count == 0)
        {
            var emails = records
                .Select(r => r.Values.GetValueOrDefault("email", "").Trim().ToLowerInvariant())
                .Where(e => e.Length > 0).Distinct().ToList();
            var taken = (await db.Users.Where(u => emails.Contains(u.Email)).Select(u => u.Email).ToListAsync(ct)).ToHashSet();
            var seen = new Dictionary<string, int>();

            foreach (var (line, values) in records)
            {
                var request = new CreateCustomerRequest
                {
                    Name = values["name"].Trim(),
                    Email = values["email"].Trim(),
                    Phone = values["phone"].Trim(),
                };
                var errors = Validate(request, new() { ["Name"] = "name", ["Email"] = "email", ["Phone"] = "phone" });

                string email = request.Email.ToLowerInvariant();
                if (email.Length > 0)
                {
                    if (taken.Contains(email)) errors.Add(new() { Column = "email", Message = $"A user with the email {email} already exists." });
                    if (seen.TryGetValue(email, out int first)) errors.Add(new() { Column = "email", Message = $"The email {email} is also on line {first}." });
                    else seen[email] = line;
                }
                rows.Add(new ImportRowDto { Line = line, Values = values, Errors = errors });
                requests.Add(request);
            }
        }
        return (new ImportPreviewDto { Kind = "customers", Columns = CustomerColumns, FileErrors = fileErrors, Rows = rows }, requests);
    }

    // ---- meters ----

    public async Task<ImportPreviewDto> PreviewMetersAsync(string text, CancellationToken ct) =>
        (await CheckMetersAsync(text, ct)).Preview;

    public async Task<CommitOutcome> CommitMetersAsync(string text, CancellationToken ct)
    {
        var (preview, rows) = await CheckMetersAsync(text, ct);
        if (!preview.CanCommit) return new(null, preview, null);

        int zoneId = user.RequireZoneId();
        var activatedAt = clock.GetUtcNow();
        var created = rows.Select(r => new Meter
        {
            MeterNumber = r.Request.MeterNumber.Trim().ToUpperInvariant(),
            OwnerId = r.OwnerId,
            ZoneId = zoneId,
            Address = r.Request.Address.Trim(),
            TariffCategory = r.Request.TariffCategory,
            InstalledOn = r.Request.InstalledOn!.Value,
            Latitude = r.Request.Latitude,
            Longitude = r.Request.Longitude,
            Status = MeterStatus.Active,
            ActivatedAt = activatedAt,
        }).ToList();

        string? conflict = await SaveAllAsync(async () =>
        {
            db.Meters.AddRange(created);
            foreach (var m in created) audit.Add("Add meter (CSV import)", "Meter", m.MeterNumber, zoneId);
            audit.Add($"Import meters ({created.Count})", "Import", null, zoneId);
            await db.SaveChangesAsync(ct);
        }, ct);
        if (conflict is not null) return new(null, null, conflict);

        return new(new ImportResultDto { Kind = "meters", Created = created.Count }, null, null);
    }

    private async Task<(ImportPreviewDto Preview, List<(CreateMeterRequest Request, int OwnerId)> Rows)> CheckMetersAsync(
        string text, CancellationToken ct)
    {
        var (fileErrors, records) = ReadTable(text, MeterColumns, MeterOptionalColumns);
        var rows = new List<ImportRowDto>();
        var valid = new List<(CreateMeterRequest, int)>();
        if (fileErrors.Count == 0)
        {
            int zoneId = user.RequireZoneId();
            var numbers = records.Select(r => r.Values["meterNumber"].Trim().ToUpperInvariant()).Where(n => n.Length > 0).Distinct().ToList();
            var takenNumbers = (await db.Meters.Where(m => numbers.Contains(m.MeterNumber)).Select(m => m.MeterNumber).ToListAsync(ct)).ToHashSet();

            // Owners: active customers of the caller's zone only. Anyone else reads as "not found",
            // so the file cannot be used to learn about other zones.
            var ownerEmails = records.Select(r => r.Values["ownerEmail"].Trim().ToLowerInvariant()).Where(e => e.Length > 0).Distinct().ToList();
            var owners = await db.Users
                .Where(u => ownerEmails.Contains(u.Email) && u.ZoneId == zoneId && u.Role == RoleValues.Customer && u.Status == ActiveStatus.Active)
                .ToDictionaryAsync(u => u.Email, u => u.UserId, ct);
            var seen = new Dictionary<string, int>();
            var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5)).DateTime);

            foreach (var (line, values) in records)
            {
                var errors = new List<ImportErrorDto>();
                var request = new CreateMeterRequest
                {
                    MeterNumber = values["meterNumber"].Trim().ToUpperInvariant(),
                    OwnerId = 1, // checked below by email
                    Address = values["address"].Trim(),
                    TariffCategory = values["tariffCategory"].Trim(),
                    InstalledOn = ParseDate(values["installedDate"], errors),
                    Latitude = ParseDecimal(values.GetValueOrDefault("latitude", ""), "latitude", errors),
                    Longitude = ParseDecimal(values.GetValueOrDefault("longitude", ""), "longitude", errors),
                };
                errors.AddRange(Validate(request, new()
                {
                    ["MeterNumber"] = "meterNumber", ["Address"] = "address", ["TariffCategory"] = "tariffCategory",
                    ["InstalledOn"] = "installedDate", ["Latitude"] = "latitude", ["Longitude"] = "longitude",
                }).Where(e => !errors.Any(x => x.Column == e.Column))); // a parse error already explains the cell

                if (request.InstalledOn > today)
                    errors.Add(new() { Column = "installedDate", Message = "Installation date cannot be in the future." });

                string number = request.MeterNumber;
                if (number.Length > 0)
                {
                    if (takenNumbers.Contains(number)) errors.Add(new() { Column = "meterNumber", Message = $"Meter {number} already exists." });
                    if (seen.TryGetValue(number, out int first)) errors.Add(new() { Column = "meterNumber", Message = $"Meter {number} is also on line {first}." });
                    else seen[number] = line;
                }

                string ownerEmail = values["ownerEmail"].Trim().ToLowerInvariant();
                int ownerId = 0;
                if (ownerEmail.Length == 0) errors.Add(new() { Column = "ownerEmail", Message = "The owner's email is required." });
                else if (!owners.TryGetValue(ownerEmail, out ownerId))
                    errors.Add(new() { Column = "ownerEmail", Message = $"No active customer of your zone has the email {ownerEmail}." });

                rows.Add(new ImportRowDto { Line = line, Values = values, Errors = errors });
                valid.Add((request, ownerId));
            }
        }
        return (new ImportPreviewDto { Kind = "meters", Columns = MeterColumns, FileErrors = fileErrors, Rows = rows }, valid);
    }

    // ---- shared ----

    /// <summary>Header + rows as column -> value. File errors stop the row checks.</summary>
    private static (List<string> Errors, List<(int Line, Dictionary<string, string> Values)> Records) ReadTable(
        string text, string[] required, string[] optional)
    {
        var errors = new List<string>();
        var records = new List<(int, Dictionary<string, string>)>();
        var table = CsvTable.Parse(text.TrimStart('\uFEFF'));
        if (table.Count == 0)
        {
            errors.Add("The file is empty.");
            return (errors, records);
        }

        // Header names match case-insensitively; unknown columns are ignored.
        var known = required.Concat(optional).ToList();
        var header = table[0].Cells.Select(h => known.FirstOrDefault(k => k.Equals(h.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
        var missing = required.Where(r => !header.Contains(r)).ToList();
        if (missing.Count > 0) errors.Add($"Missing column(s): {string.Join(", ", missing)}. The first line must be: {string.Join(",", required)}.");
        var dupes = header.Where(h => h is not null).GroupBy(h => h).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (dupes.Count > 0) errors.Add($"Column(s) listed twice: {string.Join(", ", dupes)}.");
        if (table.Count == 1) errors.Add("The file has a header but no rows.");
        if (table.Count - 1 > MaxRows) errors.Add($"The file has {table.Count - 1} rows; import at most {MaxRows} at a time.");
        if (errors.Count > 0) return (errors, records);

        foreach (var record in table.Skip(1))
        {
            var values = known.ToDictionary(k => k, _ => "");
            for (int i = 0; i < header.Count && i < record.Cells.Count; i++)
            {
                if (header[i] is string column) values[column] = Unprotect(record.Cells[i].Trim());
            }
            records.Add((record.Line, values));
        }
        return (errors, records);
    }

    // Our CSV exports put a ' before cells starting with = + - @ (formula injection guard);
    // take it off again so an exported file can be imported as it is.
    private static string Unprotect(string value) =>
        value.Length > 1 && value[0] == '\'' && value[1] is '=' or '+' or '-' or '@' ? value[1..] : value;

    /// <summary>The contract's own rules ([Required], formats, ranges), reported per CSV column.</summary>
    private static List<ImportErrorDto> Validate(object request, Dictionary<string, string> columns)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results
            .Select(r => new ImportErrorDto
            {
                Column = r.MemberNames.Select(m => columns.GetValueOrDefault(m)).FirstOrDefault(c => c is not null),
                Message = r.ErrorMessage ?? "Invalid value.",
            })
            .Where(e => e.Column is not null)
            .ToList();
    }

    private static DateOnly? ParseDate(string value, List<ImportErrorDto> errors)
    {
        if (string.IsNullOrWhiteSpace(value)) return null; // [Required] reports it
        if (DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        errors.Add(new() { Column = "installedDate", Message = "Use the date format YYYY-MM-DD, e.g. 2026-11-01." });
        return null;
    }

    private static decimal? ParseDecimal(string value, string column, List<ImportErrorDto> errors)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (decimal.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) return number;
        errors.Add(new() { Column = column, Message = $"The {column} must be a number, e.g. 12.9141." });
        return null;
    }

    /// <summary>Runs the saves in one transaction. A unique-key clash (someone saved the same email or
    /// meter number meanwhile) rolls everything back and returns a message.</summary>
    private async Task<string?> SaveAllAsync(Func<Task> save, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await save();
            await tx.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "CSV import rolled back");
            db.ChangeTracker.Clear();
            return "Another change saved the same email or meter number while importing. Nothing was imported; preview the file again.";
        }
    }

    private async Task SendSetupEmailAsync(string email, CancellationToken ct)
    {
        var resets = services.GetService<PasswordResetService>();
        if (resets is null)
        {
            logger.LogWarning("Email is not configured; imported customers must use Forgot password.");
            return;
        }

        try
        {
            await resets.RequestResetAsync(email, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not send the password setup email to an imported customer.");
        }
    }

    /// <summary>The uploaded file as text (UTF-8; a BOM is dropped).</summary>
    public static async Task<string> ReadTextAsync(IFormFile file, CancellationToken ct)
    {
        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(ct);
    }
}
