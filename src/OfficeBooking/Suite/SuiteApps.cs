namespace OfficeBooking.Suite;

/// <summary>
/// The apps of Business Suite by their ids. Their names are product names and are the same in every language.
/// </summary>
public static class SuiteApps
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["business-calendar"] = "Business Calendar",
        ["business-checklists"] = "Business Checklists",
        ["cashflow-planner"] = "Cashflow Planner",
        ["contract-reminder"] = "Contract Reminder",
        ["csv-excel-toolbox"] = "CSV and Excel Toolbox",
        ["document-expiry-tracker"] = "Document Expiry Tracker",
        ["employee-onboarding"] = "Employee Onboarding",
        ["equipment-checkout"] = "Equipment Checkout",
        ["expense-calculator"] = "Expense Calculator",
        ["handover-log"] = "Handover Log",
        ["meeting-minutes"] = "Meeting Minutes",
        ["mileage-tracker"] = "Mileage Tracker",
        ["office-booking"] = "Office Booking",
        ["price-list-builder"] = "Price List Builder",
        ["quotation-calculator"] = "Quotation Calculator",
        ["staff-manager"] = "Staff Manager",
        ["stock-counter"] = "Stock Counter",
        ["timesheet"] = "Timesheet",
    };

    /// <summary>The ids of the apps this version knows.</summary>
    public static IReadOnlyCollection<string> Ids => Names.Keys;

    /// <summary>The app's name in the language, or null for an app that is not in the list.</summary>
    public static string? Known(string app, string language)
    {
        ArgumentNullException.ThrowIfNull(app);
        return Names.TryGetValue(app, out var name) ? name : null;
    }

    /// <summary>The app's name in the language, or its id for an app that is not in the list.</summary>
    public static string Name(string app, string language) => Known(app, language) ?? app;
}
