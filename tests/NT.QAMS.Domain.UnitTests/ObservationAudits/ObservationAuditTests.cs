using FluentAssertions;
using NT.QAMS.Domain.ObservationAudits;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Domain.UnitTests.ObservationAudits;

/// <summary>
/// An observation audit counts opportunities and compliant observations per
/// criterion; the figures quoted for a unit and a month are sums of these counts,
/// so the counting rules are the calculation.
/// </summary>
public class ObservationAuditTests
{
    private static readonly ObservationTool HandHygiene = ObservationToolCatalog.Find(ObservationToolCatalog.HandHygiene)!;
    private static readonly DateOnly Day = new(2026, 12, 6);
    private static readonly Guid Observer = Guid.CreateVersion7();
    private static readonly DateTimeOffset At = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static ObservationAudit Audit(params ObservationCount[] counts) =>
        ObservationAudit.Record("OBS-2026-0001", HandHygiene, " ICU ", Day, Day, Observer, counts, " Morning shift ");

    [Fact]
    public void An_audit_totals_its_criteria_and_gives_compliance_to_one_decimal()
    {
        var audit = Audit(
            new ObservationCount("before-patient", 12, 9),
            new ObservationCount("after-patient", 9, 8),
            new ObservationCount("before-aseptic", 0, 0));

        audit.Unit.Should().Be("ICU");
        audit.Notes.Should().Be("Morning shift");
        audit.Status.Should().Be(ObservationAuditStatus.Recorded);
        audit.Lines.Select(l => l.CriterionKey).Should().Equal(["before-patient", "after-patient"], "a criterion never observed is left out");
        audit.Opportunities.Should().Be(21);
        audit.Compliant.Should().Be(17);
        audit.CompliancePercent.Should().Be(81.0m, "17 ÷ 21 = 80.95 %");
    }

    [Fact]
    public void A_percentage_is_absent_when_nothing_was_observed()
    {
        ObservationAudit.Percent(0, 0).Should().BeNull();
        ObservationAudit.Percent(0, 4).Should().Be(0m);
        ObservationAudit.Percent(1, 3).Should().Be(33.3m);
        ObservationAudit.Percent(1, 16).Should().Be(6.3m, "6.25 rounds away from zero, not to the even digit");
    }

    [Theory]
    [InlineData("no-such-criterion", 3, 3, "OBS-003")]
    [InlineData("before-patient", 3, 4, "OBS-004")]
    [InlineData("before-patient", 3, -1, "OBS-004")]
    [InlineData("before-patient", -1, 0, "OBS-004")]
    [InlineData("before-patient", 0, 0, "OBS-005")]
    public void A_count_that_cannot_be_true_is_refused(string criterion, int opportunities, int compliant, string code)
    {
        var act = () => Audit(new ObservationCount(criterion, opportunities, compliant));
        act.Should().Throw<DomainException>().Which.Code.Should().Be(code);
    }

    [Fact]
    public void A_criterion_is_counted_once_per_audit()
    {
        var act = () => Audit(new ObservationCount("before-patient", 3, 3), new ObservationCount("before-patient", 2, 1));
        act.Should().Throw<DomainException>().Which.Code.Should().Be("OBS-003");
    }

    [Fact]
    public void An_audit_needs_a_unit_and_cannot_be_dated_after_the_latest_date()
    {
        ObservationCount[] counts = [new("before-patient", 3, 3)];

        var noUnit = () => ObservationAudit.Record("OBS-1", HandHygiene, " ", Day, Day, Observer, counts, null);
        noUnit.Should().Throw<DomainException>().Which.Code.Should().Be("OBS-001");

        var future = () => ObservationAudit.Record("OBS-1", HandHygiene, "ICU", Day.AddDays(1), Day, Observer, counts, null);
        future.Should().Throw<DomainException>().Which.Code.Should().Be("OBS-002");
    }

    [Fact]
    public void Voiding_needs_a_reason_and_happens_once()
    {
        var audit = Audit(new ObservationCount("before-patient", 3, 3));

        var noReason = () => audit.Void(Observer, " ", At);
        noReason.Should().Throw<DomainException>().Which.Code.Should().Be("OBS-010");

        audit.Void(Observer, " Wrong unit ", At);
        audit.Status.Should().Be(ObservationAuditStatus.Voided);
        audit.VoidReason.Should().Be("Wrong unit");
        audit.VoidedBy.Should().Be(Observer);
        audit.VoidedAtUtc.Should().Be(At);
        audit.Opportunities.Should().Be(3, "the counts stay on the trail");

        var again = () => audit.Void(Observer, "Again", At);
        again.Should().Throw<InvalidStateTransitionException>().Which.Code.Should().Be("OBS-011");
    }

    [Fact]
    public void Every_shipped_tool_has_a_unique_code_and_unique_well_formed_criteria()
    {
        ObservationToolCatalog.All.Select(t => t.Code).Should().OnlyHaveUniqueItems();
        foreach (var tool in ObservationToolCatalog.All)
        {
            tool.Criteria.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
            tool.Criteria.Should().OnlyContain(c => c.Length <= 50 && c == c.ToLowerInvariant() && !c.Contains(' '));
        }

        ObservationToolCatalog.Find("no-such-tool").Should().BeNull();
    }
}
