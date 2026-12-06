using FluentAssertions;
using NT.QAMS.Domain.Registers;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Domain.UnitTests.Registers;

/// <summary>
/// A register with a source holds only records raised against a record of that
/// kind; a register without one holds none that are.
/// </summary>
public class RegisterSourceTests
{
    private static RegisterText T(string en) => new(en, en + " (ar)", en + " (fr)");

    private static RegisterDefinition Definition(RegisterSourceKind? source) =>
        RegisterDefinition.Create("test-register", 1, new RegisterSpec(
            T("Test register"),
            "TST",
            [],
            [new("subject", T("Subject"), RegisterFieldType.Text, Required: true)],
            [new("draft", T("Draft")), new("approved", T("Approved"))],
            Source: source));

    private static RegisterRecord Create(RegisterDefinition definition, RegisterSourceLink? source) =>
        RegisterRecord.Create(
            definition, "TST-2026-0001", "First record",
            new Dictionary<string, string?> { ["subject"] = "Centrifuge" }, null, null, source);

    private static string CodeOf(Action act) => act.Should().Throw<DomainException>().Which.Code;

    [Fact]
    public void A_record_keeps_the_kind_id_and_label_of_its_source()
    {
        var sourceId = Guid.CreateVersion7();

        var record = Create(Definition(RegisterSourceKind.Equipment), new RegisterSourceLink(sourceId, "  EQ-0001 — Analyser A "));

        record.SourceKind.Should().Be(RegisterSourceKind.Equipment);
        record.SourceId.Should().Be(sourceId);
        record.SourceRef.Should().Be("EQ-0001 — Analyser A");
    }

    [Fact]
    public void A_label_longer_than_the_column_is_cut_to_fit()
    {
        var record = Create(
            Definition(RegisterSourceKind.QcRun),
            new RegisterSourceLink(Guid.CreateVersion7(), new string('x', RegisterRecord.MaxSourceRefLength + 40)));

        record.SourceRef.Should().HaveLength(RegisterRecord.MaxSourceRefLength);
    }

    [Fact]
    public void A_register_with_a_source_refuses_a_record_without_a_whole_one()
    {
        var definition = Definition(RegisterSourceKind.Equipment);

        CodeOf(() => Create(definition, null)).Should().Be("REG-049");
        CodeOf(() => Create(definition, new RegisterSourceLink(Guid.Empty, "EQ-0001"))).Should().Be("REG-049");
        CodeOf(() => Create(definition, new RegisterSourceLink(Guid.CreateVersion7(), " "))).Should().Be("REG-049");
    }

    [Fact]
    public void A_register_without_a_source_refuses_one_and_its_records_carry_none()
    {
        var definition = Definition(null);

        CodeOf(() => Create(definition, new RegisterSourceLink(Guid.CreateVersion7(), "EQ-0001"))).Should().Be("REG-050");

        var record = Create(definition, null);
        record.SourceKind.Should().BeNull();
        record.SourceId.Should().BeNull();
        record.SourceRef.Should().BeNull();
    }
}
