using OfficeBooking.Domain;

namespace OfficeBooking.Localization;

/// <summary>The texts an administrator typed, in a person's language: the Chinese one when there is one.</summary>
public static class ContentText
{
    public static string NameIn(this Resource resource, string language) => Pick(language, resource.Name, resource.NameZh)!;

    public static string? LocationIn(this Resource resource, string language) => Pick(language, resource.Location, resource.LocationZh);

    public static string NameIn(this EquipmentItem item, string language) => Pick(language, item.Name, item.NameZh)!;

    public static string DisplayName(this Resource resource) => resource.NameIn(Text.CurrentLanguage);

    public static string? DisplayLocation(this Resource resource) => resource.LocationIn(Text.CurrentLanguage);

    public static string? DisplayDescription(this Resource resource) =>
        Pick(Text.CurrentLanguage, resource.Description, resource.DescriptionZh);

    public static string DisplayName(this EquipmentItem item) => item.NameIn(Text.CurrentLanguage);

    private static string? Pick(string language, string? original, string? chinese) =>
        Text.Normalize(language) == "zh" && !string.IsNullOrWhiteSpace(chinese) ? chinese : original;
}
