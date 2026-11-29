using AzurePipelines.Guidelines.Core;
using FluentAssertions;
using Xunit;

namespace AzurePipelines.Guidelines.Core.Tests;

public sealed class GuidelineRepositoryTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    private static GuidelineDefinition MakeGuideline(
        string id,
        GuidelineCategory category = GuidelineCategory.General,
        GuidelineSeverity severity = GuidelineSeverity.Do) =>
        new(
            new GuidelineId(id),
            category,
            severity,
            Title: $"Title for {id}",
            Description: $"Description for {id}",
            Rationale: null,
            Tags: [],
            DetectionHints: [],
            Fix: null,
            References: []);

    // ── Constructor ───────────────────────────────────────────────────────────

    [Fact]
    public void Constructor_GivenNullList_ShouldThrowArgumentNullException()
    {
        // Arrange / Act
        Action act = () => _ = new GuidelineRepository(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    // ── GetAll ────────────────────────────────────────────────────────────────

    [Fact]
    public void GetAll_GivenEmptyList_ShouldReturnEmptyCollection()
    {
        // Arrange
        GuidelineRepository sut = new([]);

        // Act
        IReadOnlyList<GuidelineDefinition> result = sut.GetAll();

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void ContentVersion_GivenEmptyRepository_ShouldReturnSha256HexValue()
    {
        // Arrange
        GuidelineRepository sut = new([]);

        // Act
        string result = sut.ContentVersion;

        // Assert
        result.Should().HaveLength(64);
        result.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void ContentVersion_GivenGuidelines_ShouldReturnSha256HexValue()
    {
        // Arrange
        GuidelineRepository sut = new([MakeGuideline("ADOG-STEPS-001")]);

        // Act
        string result = sut.ContentVersion;

        // Assert
        result.Should().HaveLength(64);
        result.Should().MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact]
    public void ContentVersion_GivenEquivalentGuidelines_ShouldBeStable()
    {
        // Arrange
        GuidelineDefinition guideline = MakeGuideline("ADOG-STEPS-001");

        // Act
        string first = new GuidelineRepository([guideline]).ContentVersion;
        string second = new GuidelineRepository([guideline with { }]).ContentVersion;

        // Assert
        first.Should().Be(second);
    }

    [Fact]
    public void ContentVersion_GivenChangedDetailFields_ShouldChange()
    {
        // Arrange
        GuidelineDefinition guideline = MakeGuideline("ADOG-STEPS-001");
        string original = new GuidelineRepository([guideline]).ContentVersion;
        GuidelineDefinition[] changes =
        [
            guideline with { Rationale = "Reason" },
            guideline with { Tags = ["tag"] },
            guideline with { DetectionHints = [new(DetectionKind.Regex, PipelineScope.Step, "pattern", "hint")] },
            guideline with { Fix = new FixGuidance("fix", "before", "after") },
            guideline with { References = ["https://example.test"] },
        ];

        // Act / Assert
        foreach (GuidelineDefinition changed in changes)
        {
            new GuidelineRepository([changed]).ContentVersion.Should().NotBe(original);
        }
    }

    [Fact]
    public void ContentVersion_GivenDelimiterCharactersInDifferentFields_ShouldDiffer()
    {
        // Arrange
        GuidelineDefinition first = MakeGuideline("ADOG-STEPS-001") with
        {
            Title = "a|b",
            Description = "c"
        };
        GuidelineDefinition second = first with
        {
            Title = "a",
            Description = "b|c"
        };

        // Act / Assert
        new GuidelineRepository([first]).ContentVersion.Should().NotBe(new GuidelineRepository([second]).ContentVersion);
    }

    [Fact]
    public void ContentVersion_GivenMutableInput_ShouldRemainConsistentWithStoredSnapshot()
    {
        // Arrange
        string[] tags = ["original"];
        DetectionHint[] hints = [new(DetectionKind.Regex, PipelineScope.Step, "pattern", "hint")];
        string[] references = ["https://example.test/original"];
        GuidelineDefinition guideline = MakeGuideline("ADOG-STEPS-001") with
        {
            Tags = tags,
            DetectionHints = hints,
            References = references,
        };
        List<GuidelineDefinition> input = [guideline];
        GuidelineRepository sut = new(input);
        string version = sut.ContentVersion;

        // Act
        tags[0] = "changed";
        hints[0] = hints[0] with
        {
            Expression = "changed"
        };
        references[0] = "https://example.test/changed";
        input.Clear();

        // Assert
        GuidelineDefinition stored = sut.GetAll().Should().ContainSingle().Subject;
        stored.Tags.Should().Equal("original");
        stored.DetectionHints.Should().ContainSingle().Which.Expression.Should().Be("pattern");
        stored.References.Should().Equal("https://example.test/original");
        sut.ContentVersion.Should().Be(version);
        new GuidelineRepository(sut.GetAll()).ContentVersion.Should().Be(version);
        ((IList<GuidelineDefinition>)sut.GetAll()).IsReadOnly.Should().BeTrue();
        ((IList<string>)stored.Tags).IsReadOnly.Should().BeTrue();
        ((IList<DetectionHint>)stored.DetectionHints).IsReadOnly.Should().BeTrue();
        ((IList<string>)stored.References).IsReadOnly.Should().BeTrue();
    }

    [Fact]
    public void GetAll_GivenTwoGuidelines_ShouldReturnBoth()
    {
        // Arrange
        GuidelineDefinition[] guidelines =
        [
            MakeGuideline("ADOG-STEPS-001"),
            MakeGuideline("ADOG-STEPS-002"),
        ];
        GuidelineRepository sut = new(guidelines);

        // Act
        IReadOnlyList<GuidelineDefinition> result = sut.GetAll();

        // Assert
        result.Should().HaveCount(2);
        result.Should().BeEquivalentTo(guidelines);
    }

    // ── FindById ──────────────────────────────────────────────────────────────

    [Fact]
    public void FindById_GivenNullId_ShouldThrowArgumentNullException()
    {
        // Arrange
        GuidelineRepository sut = new([]);

        // Act
        Action act = () => _ = sut.FindById(null!);

        // Assert
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void FindById_GivenKnownId_ShouldReturnGuideline()
    {
        // Arrange
        GuidelineDefinition target = MakeGuideline("ADOG-STEPS-001");
        GuidelineRepository sut = new([target, MakeGuideline("ADOG-STEPS-002")]);

        // Act
        GuidelineDefinition? result = sut.FindById(new GuidelineId("ADOG-STEPS-001"));

        // Assert
        result.Should().NotBeNull();
        result!.Id.Value.Should().Be("ADOG-STEPS-001");
    }

    [Fact]
    public void FindById_GivenUnknownId_ShouldReturnNull()
    {
        // Arrange
        GuidelineRepository sut = new([MakeGuideline("ADOG-STEPS-001")]);

        // Act
        GuidelineDefinition? result = sut.FindById(new GuidelineId("ADOG-STEPS-099"));

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void FindById_GivenEmptyRepository_ShouldReturnNull()
    {
        // Arrange
        GuidelineRepository sut = new([]);

        // Act
        GuidelineDefinition? result = sut.FindById(new GuidelineId("ADOG-STEPS-001"));

        // Assert
        result.Should().BeNull();
    }

    // ── GetByCategory ─────────────────────────────────────────────────────────

    [Fact]
    public void GetByCategory_GivenMatchingGuidelines_ShouldReturnOnlyThoseGuidelines()
    {
        // Arrange
        GuidelineDefinition stepsGuideline1 = MakeGuideline("ADOG-STEPS-001", GuidelineCategory.Steps);
        GuidelineDefinition stepsGuideline2 = MakeGuideline("ADOG-STEPS-002", GuidelineCategory.Steps);
        GuidelineDefinition jobsGuideline = MakeGuideline("ADOG-JOBS-001", GuidelineCategory.Jobs);
        GuidelineRepository sut = new([stepsGuideline1, jobsGuideline, stepsGuideline2]);

        // Act
        IReadOnlyList<GuidelineDefinition> result = sut.GetByCategory(GuidelineCategory.Steps);

        // Assert
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(g => g.Category.Should().Be(GuidelineCategory.Steps));
    }

    [Fact]
    public void GetByCategory_GivenNoMatchingGuidelines_ShouldReturnEmptyCollection()
    {
        // Arrange
        GuidelineRepository sut = new([MakeGuideline("ADOG-STEPS-001", GuidelineCategory.Steps)]);

        // Act
        IReadOnlyList<GuidelineDefinition> result = sut.GetByCategory(GuidelineCategory.Jobs);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void GetByCategory_GivenEmptyRepository_ShouldReturnEmptyCollection()
    {
        // Arrange
        GuidelineRepository sut = new([]);

        // Act
        IReadOnlyList<GuidelineDefinition> result = sut.GetByCategory(GuidelineCategory.Steps);

        // Assert
        result.Should().BeEmpty();
    }
}
