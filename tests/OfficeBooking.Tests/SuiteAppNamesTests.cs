using System.Text.RegularExpressions;
using OfficeBooking.Localization;
using OfficeBooking.Suite;

namespace OfficeBooking.Tests;

/// <summary>The apps of the suite have a Finnish name in Finnish and an English one in English, never a mix.</summary>
public sealed partial class SuiteAppNamesTests
{
    // No name of an app or of the suite starts with "JSP-"; only the maker is JSP-IT Solutions.
    [GeneratedRegex("JSP-(?!IT Solutions)")]
    private static partial Regex ProductPrefix();

    [Theory]
    [InlineData("business-calendar", "Business Calendar")]
    [InlineData("business-checklists", "Business Checklists")]
    [InlineData("cashflow-planner", "Cashflow Planner")]
    [InlineData("contract-reminder", "Contract Reminder")]
    [InlineData("csv-excel-toolbox", "CSV and Excel Toolbox")]
    [InlineData("document-expiry-tracker", "Document Expiry Tracker")]
    [InlineData("employee-onboarding", "Employee Onboarding")]
    [InlineData("equipment-checkout", "Equipment Checkout")]
    [InlineData("expense-calculator", "Expense Calculator")]
    [InlineData("handover-log", "Handover Log")]
    [InlineData("meeting-minutes", "Meeting Minutes")]
    [InlineData("mileage-tracker", "Mileage Tracker")]
    [InlineData("office-booking", "Office Booking")]
    [InlineData("price-list-builder", "Price List Builder")]
    [InlineData("quotation-calculator", "Quotation Calculator")]
    [InlineData("staff-manager", "Staff Manager")]
    [InlineData("stock-counter", "Stock Counter")]
    [InlineData("timesheet", "Timesheet")]
    public void An_app_is_called_by_the_name_of_the_language(string app, string english)
    {
        Assert.Equal(english, SuiteApps.Name(app, "en"));
        Assert.Equal(english, SuiteApps.Name(app, "zh"));
    }

    [Fact]
    public void Every_app_of_the_suite_is_known_and_an_unknown_one_is_shown_by_its_id()
    {
        Assert.Equal(18, SuiteApps.Ids.Count);
        Assert.Null(SuiteApps.Known("some-new-app", "zh"));
        Assert.Equal("some-new-app", SuiteApps.Name("some-new-app", "zh"));
    }

    [Theory]
    [InlineData("zh", "en")]
    [InlineData("en", "zh")]
    public void The_texts_have_only_the_names_of_their_own_language(string language, string other)
    {
        var texts = Text.All(language);
        var foreign = SuiteApps.Ids.Select(id => SuiteApps.Name(id, other)).ToList();

        // This copy is branded: the app is shown under the business's own name in both languages.
        Assert.Equal("Work Commons", texts["app.name"]);
        Assert.Empty(texts.Where(t => ProductPrefix().IsMatch(t.Value)
            || foreign.Any(name => t.Value.Contains(name, StringComparison.Ordinal))).Select(t => $"{t.Key}: {t.Value}"));
    }
}
