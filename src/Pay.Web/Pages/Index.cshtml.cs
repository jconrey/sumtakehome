using Pay.Core;
using Pay.Web.Site;

namespace Pay.Web.Pages;

/// <summary>
/// The national paycheck calculator at /: federal taxes on one paycheck for a W-2 employee or a 1099 contractor, from a
/// salary or an hourly rate, with the W-4 and pre-tax deductions. No state; each state has its own page.
/// </summary>
public class IndexModel(TaxTables tables, TraceLabels labels) : PaycheckPageModel(tables, labels)
{
    public void OnGet() => Calculate(null);
}
