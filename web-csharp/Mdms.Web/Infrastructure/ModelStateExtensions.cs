using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mdms.Web.Infrastructure;

public static class ModelStateExtensions
{
    /// <summary>
    /// Shows the API's field errors (from a 400) under the matching form fields.
    /// <paramref name="prefix"/> is the form's name in the view model, e.g. "Form" or "Profile".
    /// </summary>
    public static void AddApiErrors(this ModelStateDictionary modelState, ApiValidationException ex, string prefix = "")
    {
        foreach ((string key, string[] messages) in ex.Errors)
        {
            // The API names fields like "LowConsumptionKwh" (or "$.lowConsumptionKwh" for bad JSON).
            string field = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
            if (field.Length > 0) field = char.ToUpperInvariant(field[0]) + field[1..];
            string modelKey = field.Length == 0 || field == "$" ? string.Empty
                : prefix.Length == 0 ? field : $"{prefix}.{field}";
            foreach (string message in messages) modelState.AddModelError(modelKey, message);
        }
        if (ex.Errors.Count == 0) modelState.AddModelError(string.Empty, "The API rejected some values.");
    }
}
