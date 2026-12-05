using FluentAssertions;
using NT.QAMS.Domain.Registers;
using NT.QAMS.SharedKernel.Primitives;
using Xunit;

namespace NT.QAMS.Domain.UnitTests.Registers;

/// <summary>
/// The register engine's rules: a definition must be storable and drawable in
/// three languages, a record's values are checked against its definition, and a
/// record moves one stage at a time until it is closed for good.
/// </summary>
public class RegisterEngineTests
{
    private static readonly Guid Reviewer = Guid.CreateVersion7();
    private static readonly DateTimeOffset At = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static RegisterText T(string en) => new(en, en + " (ar)", en + " (fr)");

    private static RegisterSpec Spec(
        IReadOnlyList<RegisterField>? fields = null, IReadOnlyList<RegisterStage>? stages = null, string prefix = "TST") =>
        new(
            T("Test register"),
            prefix,
            [],
            fields ??
            [
                new("subject", T("Subject"), RegisterFieldType.Text, Required: true),
                new("detail", T("Detail"), RegisterFieldType.LongText),
                new("count", T("Count"), RegisterFieldType.Number),
                new("checked-on", T("Checked on"), RegisterFieldType.Date),
                new("outcome", T("Outcome"), RegisterFieldType.Choice, Choices:
                [
                    new RegisterChoice("ok", T("Acceptable")),
                    new RegisterChoice("not-ok", T("Not acceptable")),
                ]),
                new("confirmed", T("Confirmed"), RegisterFieldType.YesNo),
            ],
            stages ??
            [
                new("draft", T("Draft")),
                new("review", T("Under review")),
                new("approved", T("Approved")),
            ]);

    private static RegisterDefinition Definition(RegisterSpec? spec = null) =>
        RegisterDefinition.Create("test-register", 1, spec ?? Spec());

    private static Dictionary<string, string?> Values(params (string Key, string? Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value);

    private static RegisterRecord NewRecord(RegisterDefinition definition) =>
        RegisterRecord.Create(definition, "TST-2026-0001", "First record", Values(("subject", "Centrifuge")), null, null);

    private static string CodeOf(Action act) => act.Should().Throw<DomainException>().Which.Code;

    // ── Definitions ──────────────────────────────────────────────────────────

    [Fact]
    public void Every_shipped_register_is_a_valid_definition_with_its_own_code_and_prefix()
    {
        var built = SystemRegisterCatalog.All
            .Select(r => RegisterDefinition.Create(r.Code, 1, r.Spec))
            .ToList();

        built.Should().HaveCount(19);
        built.Select(d => d.Code).Should().OnlyHaveUniqueItems();
        built.Select(d => d.Spec.RefPrefix).Should().OnlyHaveUniqueItems();
        built.Should().OnlyContain(d => d.Spec.Fields.Any(f => f.Required), "a record with no required field can be saved empty");
    }

    [Fact]
    public void No_shipped_register_holds_a_stock_quantity()
    {
        var stockWords = new[] { "quantity", "stock", "on-hand", "reorder" };

        SystemRegisterCatalog.All
            .SelectMany(r => r.Spec.Fields.Select(f => f.Key))
            .Should().NotContain(key => stockWords.Any(key.Contains), "NT.QMS is not an inventory system");
    }

    [Theory]
    [InlineData("Bad Code", "REG-001")]
    [InlineData("", "REG-001")]
    public void A_register_code_is_lower_case_letters_digits_and_dashes(string code, string expected)
    {
        CodeOf(() => RegisterDefinition.Create(code, 1, Spec())).Should().Be(expected);
    }

    [Fact]
    public void A_definition_is_refused_when_it_could_not_be_stored_or_drawn()
    {
        CodeOf(() => RegisterDefinition.Create("x", 0, Spec())).Should().Be("REG-002");
        CodeOf(() => RegisterDefinition.Create("x", 1, Spec() with { Name = new RegisterText("Name", " ", "Nom") }))
            .Should().Be("REG-003");
        CodeOf(() => Definition(Spec(prefix: "toolong1"))).Should().Be("REG-004");
        CodeOf(() => Definition(Spec(fields: []))).Should().Be("REG-005");
        CodeOf(() => Definition(Spec(fields:
        [
            new("same", T("One"), RegisterFieldType.Text),
            new("same", T("Two"), RegisterFieldType.Text),
        ]))).Should().Be("REG-006");
        CodeOf(() => Definition(Spec(fields: [new("f", new RegisterText("Only English", "", ""), RegisterFieldType.Text)])))
            .Should().Be("REG-007");
        CodeOf(() => Definition(Spec(fields:
        [
            new("f", T("Free text"), RegisterFieldType.Text, Choices: [new RegisterChoice("a", T("A")), new RegisterChoice("b", T("B"))]),
        ]))).Should().Be("REG-008");
        CodeOf(() => Definition(Spec(fields:
        [
            new("f", T("Pick"), RegisterFieldType.Choice, Choices: [new RegisterChoice("only", T("Only"))]),
        ]))).Should().Be("REG-009");
        CodeOf(() => Definition(Spec(stages: [new("only", T("Only"))]))).Should().Be("REG-010");
        CodeOf(() => Definition(Spec(stages: [new("s", T("One")), new("s", T("Two"))]))).Should().Be("REG-011");
    }

    // ── Values ───────────────────────────────────────────────────────────────

    [Fact]
    public void Values_are_stored_trimmed_with_empty_ones_dropped_and_numbers_normalised()
    {
        var stored = Definition().Normalize(Values(
            ("subject", "  Centrifuge  "), ("detail", "   "), ("count", "1,250.50"),
            ("checked-on", "2026-12-06"), ("outcome", "ok"), ("confirmed", "true")));

        stored.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["subject"] = "Centrifuge",
            ["count"] = "1250.50",
            ["checked-on"] = "2026-12-06",
            ["outcome"] = "ok",
            ["confirmed"] = "true",
        });
    }

    [Theory]
    [InlineData("no-such-field", "x", "REG-020")]
    [InlineData("count", "twelve", "REG-022")]
    [InlineData("checked-on", "06/12/2026", "REG-023")]
    [InlineData("outcome", "maybe", "REG-024")]
    [InlineData("confirmed", "yes", "REG-025")]
    public void A_value_that_does_not_fit_its_field_is_refused(string key, string value, string expected)
    {
        CodeOf(() => Definition().Normalize(Values(("subject", "S"), (key, value)))).Should().Be(expected);
    }

    [Fact]
    public void A_required_field_cannot_be_left_empty_and_text_has_a_length_limit()
    {
        CodeOf(() => Definition().Normalize(Values(("detail", "no subject")))).Should().Be("REG-021");
        CodeOf(() => Definition().Normalize(null)).Should().Be("REG-021");
        CodeOf(() => Definition().Normalize(Values(("subject", new string('x', RegisterDefinition.MaxTextLength + 1)))))
            .Should().Be("REG-026");
        Definition().Normalize(Values(("subject", "S"), ("detail", new string('x', RegisterDefinition.MaxLongTextLength))))
            .Should().ContainKey("detail");
    }

    // ── Record lifecycle ─────────────────────────────────────────────────────

    [Fact]
    public void A_new_record_starts_open_in_the_first_stage_and_is_recorded()
    {
        var definition = Definition();

        var record = NewRecord(definition);

        record.Status.Should().Be(RegisterRecordStatus.Open);
        record.StageKey.Should().Be("draft");
        record.DefinitionId.Should().Be(definition.Id);
        record.RegisterCode.Should().Be("test-register");
        record.History.Should().BeEmpty();
        record.DomainEvents.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(
                new RegisterRecordCreated(record.Id, "test-register", "TST-2026-0001"),
                o => o.Excluding(e => e.EventId));
    }

    [Fact]
    public void A_record_needs_a_number_and_a_title()
    {
        var definition = Definition();

        CodeOf(() => RegisterRecord.Create(definition, " ", "Title", Values(("subject", "S")), null, null)).Should().Be("REG-030");
        CodeOf(() => RegisterRecord.Create(definition, "TST-1", " ", Values(("subject", "S")), null, null)).Should().Be("REG-032");
        CodeOf(() => RegisterRecord.Create(
                definition, "TST-1", new string('x', RegisterRecord.MaxTitleLength + 1), Values(("subject", "S")), null, null))
            .Should().Be("REG-032");
    }

    [Fact]
    public void A_record_moves_one_stage_at_a_time_and_closing_is_a_separate_act()
    {
        var definition = Definition();
        var record = NewRecord(definition);

        CodeOf(() => record.Close(definition, Reviewer, At, null)).Should().Be("REG-036");

        record.Advance(definition, Reviewer, At, "Ready for review");
        record.StageKey.Should().Be("review");

        CodeOf(() => record.Advance(definition, Reviewer, At, null)).Should().Be("REG-033");

        record.Close(definition, Reviewer, At.AddHours(1), null);

        record.StageKey.Should().Be("approved");
        record.Status.Should().Be(RegisterRecordStatus.Closed);
        record.History.Select(h => (h.FromStage, h.ToStage, h.Comment)).Should().Equal(
            ("draft", "review", "Ready for review"), ("review", "approved", null));
        record.History.Should().OnlyContain(h => h.ByUserId == Reviewer);
        record.DomainEvents.OfType<RegisterRecordClosed>().Should().ContainSingle();
        record.DomainEvents.OfType<RegisterRecordStageChanged>().Should().HaveCount(2);
    }

    [Fact]
    public void A_two_stage_register_is_closed_straight_from_its_first_stage()
    {
        var definition = Definition(Spec(stages: [new("open", T("Open")), new("completed", T("Completed"))]));
        var record = NewRecord(definition);

        CodeOf(() => record.Advance(definition, Reviewer, At, null)).Should().Be("REG-033");
        record.Close(definition, Reviewer, At, null);

        record.Status.Should().Be(RegisterRecordStatus.Closed);
    }

    [Fact]
    public void A_record_can_be_sent_back_only_with_a_reason_and_not_from_the_first_stage()
    {
        var definition = Definition();
        var record = NewRecord(definition);

        CodeOf(() => record.SendBack(definition, Reviewer, At, "No")).Should().Be("REG-034");

        record.Advance(definition, Reviewer, At, null);
        CodeOf(() => record.SendBack(definition, Reviewer, At, "  ")).Should().Be("REG-035");

        record.SendBack(definition, Reviewer, At, "Expiry date is missing");

        record.StageKey.Should().Be("draft");
        record.History[^1].Comment.Should().Be("Expiry date is missing");
    }

    [Fact]
    public void A_closed_record_cannot_be_edited_moved_or_voided()
    {
        var definition = Definition();
        var record = NewRecord(definition);
        record.Advance(definition, Reviewer, At, null);
        record.Close(definition, Reviewer, At, null);

        CodeOf(() => record.Update(definition, "New title", Values(("subject", "S")), null, null)).Should().Be("REG-031");
        CodeOf(() => record.SendBack(definition, Reviewer, At, "Reopen")).Should().Be("REG-031");
        CodeOf(() => record.Void("Entered by mistake")).Should().Be("REG-031");
        record.Title.Should().Be("First record");
    }

    [Fact]
    public void Voiding_an_open_record_needs_a_reason_and_ends_it()
    {
        var definition = Definition();
        var record = NewRecord(definition);

        CodeOf(() => record.Void(" ")).Should().Be("REG-038");
        record.Status.Should().Be(RegisterRecordStatus.Open);

        record.Void("Entered in the wrong register");

        record.Status.Should().Be(RegisterRecordStatus.Voided);
        record.VoidReason.Should().Be("Entered in the wrong register");
        record.DomainEvents.OfType<RegisterRecordVoided>().Should().ContainSingle()
            .Which.Reason.Should().Be("Entered in the wrong register");
        CodeOf(() => record.Advance(definition, Reviewer, At, null)).Should().Be("REG-031");
    }

    [Fact]
    public void An_edit_replaces_the_content_and_is_checked_like_a_new_record()
    {
        var definition = Definition();
        var record = NewRecord(definition);
        var owner = Guid.CreateVersion7();

        record.Update(definition, "  Renamed  ", Values(("subject", "Analyser"), ("count", "3")), owner, new DateOnly(2027, 1, 31));

        record.Title.Should().Be("Renamed");
        record.Values.Should().BeEquivalentTo(new Dictionary<string, string> { ["subject"] = "Analyser", ["count"] = "3" });
        record.OwnerUserId.Should().Be(owner);
        record.DueDate.Should().Be(new DateOnly(2027, 1, 31));

        CodeOf(() => record.Update(definition, "Renamed", Values(("count", "3")), owner, null)).Should().Be("REG-021");
        record.Values.Should().ContainKey("subject", "a refused edit changes nothing");
    }

    [Fact]
    public void A_record_is_handled_only_with_the_definition_version_it_was_created_under()
    {
        var first = Definition();
        var second = RegisterDefinition.Create("test-register", 2, Spec());
        var record = NewRecord(first);

        CodeOf(() => record.Update(second, "Title", Values(("subject", "S")), null, null)).Should().Be("REG-037");
        CodeOf(() => record.Advance(second, Reviewer, At, null)).Should().Be("REG-037");
    }

    [Fact]
    public void A_stage_change_must_name_who_made_it()
    {
        var definition = Definition();
        var record = NewRecord(definition);

        CodeOf(() => record.Advance(definition, Guid.Empty, At, null)).Should().Be("REG-040");
        record.StageKey.Should().Be("draft");
        record.History.Should().BeEmpty();
    }

    // ── Confidential registers, evidence, link to a nonconformance ───────────

    [Fact]
    public void Only_the_appraisal_staffing_and_budget_registers_are_confidential()
    {
        SystemRegisterCatalog.All.Where(r => r.Spec.Confidential).Select(r => r.Code).Should().BeEquivalentTo(
            [SystemRegisterCatalog.PerformanceAppraisals, SystemRegisterCatalog.StaffingPlans, SystemRegisterCatalog.BudgetReviews]);
    }

    [Fact]
    public void Evidence_is_attached_once_per_file_up_to_the_limit_and_recorded()
    {
        var record = NewRecord(Definition());
        var file = Guid.CreateVersion7();

        var id = record.AttachEvidence(file, "  certificate.pdf ", Reviewer, At);

        record.Evidence.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = id, FileId = file, FileName = "certificate.pdf", AddedByUserId = Reviewer, AddedAtUtc = At });
        record.DomainEvents.OfType<RegisterEvidenceAttached>().Should().ContainSingle();
        CodeOf(() => record.AttachEvidence(file, "again.pdf", Reviewer, At)).Should().Be("REG-043");
        CodeOf(() => record.AttachEvidence(Guid.Empty, "x.pdf", Reviewer, At)).Should().Be("REG-042");
        CodeOf(() => record.AttachEvidence(Guid.CreateVersion7(), " ", Reviewer, At)).Should().Be("REG-042");
        CodeOf(() => record.AttachEvidence(Guid.CreateVersion7(), "x.pdf", Guid.Empty, At)).Should().Be("REG-040");

        for (var i = record.Evidence.Count; i < RegisterRecord.MaxEvidenceFiles; i++)
        {
            record.AttachEvidence(Guid.CreateVersion7(), $"file-{i}.pdf", Reviewer, At);
        }

        CodeOf(() => record.AttachEvidence(Guid.CreateVersion7(), "one-too-many.pdf", Reviewer, At)).Should().Be("REG-044");
    }

    [Fact]
    public void Evidence_is_removed_only_from_an_open_record()
    {
        var definition = Definition();
        var record = NewRecord(definition);
        var id = record.AttachEvidence(Guid.CreateVersion7(), "certificate.pdf", Reviewer, At);

        CodeOf(() => record.RemoveEvidence(Guid.CreateVersion7())).Should().Be("REG-045");

        record.Advance(definition, Reviewer, At, null);
        record.Close(definition, Reviewer, At, null);

        CodeOf(() => record.RemoveEvidence(id)).Should().Be("REG-031");
        CodeOf(() => record.AttachEvidence(Guid.CreateVersion7(), "late.pdf", Reviewer, At)).Should().Be("REG-031");
        record.Evidence.Should().ContainSingle();
    }

    [Fact]
    public void A_record_points_at_one_nonconformance_and_the_link_is_recorded()
    {
        var definition = Definition();
        var record = NewRecord(definition);
        var nc = Guid.CreateVersion7();

        CodeOf(() => record.UnlinkNonconformance()).Should().Be("REG-047");
        CodeOf(() => record.LinkNonconformance(Guid.Empty, "NC-1")).Should().Be("REG-046");
        CodeOf(() => record.LinkNonconformance(nc, " ")).Should().Be("REG-046");

        record.LinkNonconformance(nc, " NC-2026-0007 ");
        record.LinkNonconformance(nc, "NC-2026-0007");

        record.LinkedNcId.Should().Be(nc);
        record.LinkedNcRef.Should().Be("NC-2026-0007");
        record.DomainEvents.OfType<RegisterRecordLinkedToNc>().Should().ContainSingle("linking the same nonconformance again records nothing");

        record.UnlinkNonconformance();
        record.LinkedNcId.Should().BeNull();
        record.DomainEvents.OfType<RegisterRecordUnlinkedFromNc>().Should().ContainSingle().Which.NcId.Should().Be(nc);

        record.Void("Entered by mistake");
        CodeOf(() => record.LinkNonconformance(nc, "NC-2026-0007")).Should().Be("REG-031");
    }
}
