using Pay.Core;
using Pay.Web.Site;

namespace Pay.Tests.Site;

public class TraceLabelsTests
{
    private static readonly TraceLabels Labels = TraceLabels.Load();
    private static readonly TaxTables Tables = TaxTables.Load();

    /// <summary>Every trace step across all the shared test vectors (the vectors cover every path the engines take).</summary>
    private static IEnumerable<PaycheckTaxCalculatorTests.VectorStep> EmittedSteps() =>
        TestVectors.Load<PaycheckTaxCalculatorTests.VectorInput, PaycheckTaxCalculatorTests.VectorExpected>("federal")
            .Cases.SelectMany(c => c.Expected.Trace)
            .Concat(TestVectors.Load<OvertimeCalculatorTests.VectorInput, OvertimeCalculatorTests.VectorExpected>("overtime")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<OvertimeDeductionCalculatorTests.VectorInput, OvertimeDeductionCalculatorTests.VectorExpected>("overtime-deduction")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<WeightedOvertimeCalculatorTests.VectorInput, WeightedOvertimeCalculatorTests.VectorExpected>("weighted-overtime")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<StateOvertimeCalculatorTests.VectorInput, StateOvertimeCalculatorTests.VectorExpected>("california-overtime")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<DoubleTimeCalculatorTests.VectorInput, DoubleTimeCalculatorTests.VectorExpected>("double-time")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<StateDailyOvertimeTests.VectorInput, StateDailyOvertimeTests.VectorExpected>("state-overtime")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<SalaryToHourlyCalculatorTests.VectorInput, SalaryToHourlyCalculatorTests.VectorExpected>("salary-to-hourly")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<TimeCardCalculatorTests.VectorInput, TimeCardCalculatorTests.VectorExpected>("time-card")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<ContractorTaxCalculatorTests.VectorInput, ContractorTaxCalculatorTests.VectorExpected>("contractor-tax")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<PtoCalculatorTests.VectorInput, PtoCalculatorTests.VectorExpected>("pto")
                .Cases.SelectMany(c => c.Expected.Trace))
            .Concat(TestVectors.Load<TimeOffPlannerTests.VectorInput, TimeOffPlannerTests.VectorExpected>("pto-planner")
                .Cases.SelectMany(c => c.Expected.Trace));

    private static HashSet<string> EmittedIds() => EmittedSteps().Select(s => s.Id).ToHashSet();

    [Fact]
    public void Every_step_the_engines_emit_has_wording()
    {
        Assert.Empty(EmittedIds().Where(id => !Labels.Steps.ContainsKey(id)));
    }

    [Fact]
    public void Every_wording_entry_is_used()
    {
        var emitted = EmittedIds();
        Assert.Empty(Labels.Steps.Keys.Where(id => !emitted.Contains(id)));
    }

    [Fact]
    public void Every_entry_is_complete()
    {
        Assert.All(Labels.Steps, kv =>
        {
            Assert.False(string.IsNullOrWhiteSpace(kv.Value.Label), kv.Key);
            Assert.False(string.IsNullOrWhiteSpace(kv.Value.Formula), kv.Key);
            Assert.Contains(kv.Value.Format, new[] { "money", "percent", "hours" });
        });
    }

    [Fact]
    public void Every_step_source_is_in_the_tax_data()
    {
        var sources = EmittedSteps().Select(s => s.Source).OfType<string>().Distinct();
        // Steps for an earlier filing year cite that year's sources.
        var known = Tables.Sources.Keys.Concat(AnnualTax.Years.SelectMany(y => AnnualTax.Load(y).Sources.Keys)).ToHashSet();
        Assert.All(sources, key => Assert.Contains(key, known));
    }
}
