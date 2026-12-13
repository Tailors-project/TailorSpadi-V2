using TailorSpadi.Application.Common;

namespace TailorSpadi.Application.Features.Categories;

public sealed record CategoryDetails(Guid Id, string Name, bool Active, int SortOrder, bool Platform = false);
public sealed record CategoryInput(string Name, bool Active, int SortOrder)
{
    public string ValidatedName()
    {
        string name = Name?.Trim() ?? "";
        if (name.Length is 0 or > 80 || name.Contains('\0') || SortOrder < 0)
        {
            throw ProblemException.BadRequest("invalid_category", "Enter a category name up to 80 characters and a nonnegative position.");
        }

        return name;
    }
}
