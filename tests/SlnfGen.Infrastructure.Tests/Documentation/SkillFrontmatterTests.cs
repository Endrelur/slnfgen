using Shouldly;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Documentation;

/// <summary>
/// Checks the header of every agent skill under skills/: it has a name and a description, the name is the folder name,
/// and the description is one short line that says when to use the skill.
/// </summary>
public sealed class SkillFrontmatterTests
{
    private const int MaximumDescriptionLength = 60;
    private const string UsePrefix = "Use when ";

    /// <summary>
    /// Lists the skill folders under the skills folder.
    /// </summary>
    /// <returns>The name of each skill folder.</returns>
    public static TheoryData<string> SkillFolders()
    {
        var folders = new TheoryData<string>();
        foreach (string folder in Directory.GetDirectories(RepositoryFiles.PathOf("skills")))
        {
            folders.Add(Path.GetFileName(folder));
        }

        return folders;
    }

    [Fact]
    public void SkillFolders_AreFound()
    {
        SkillFolders().Count.ShouldBeGreaterThan(expected: 0);
    }

    [Theory]
    [MemberData(nameof(SkillFolders))]
    public void SkillFrontmatter_ParsesAndNamesItsFolder(string folderName)
    {
        string skillPath = RepositoryFiles.PathOf("skills", folderName, "SKILL.md");

        Dictionary<string, string> header = SkillHeader.Parse(File.ReadAllLines(skillPath));

        header.ShouldContainKey("name");
        header["name"].ShouldBe(folderName);
        header.ShouldContainKey("description");
        header["description"].ShouldStartWith(UsePrefix);
        header["description"].Length.ShouldBeLessThanOrEqualTo(MaximumDescriptionLength);
    }
}
