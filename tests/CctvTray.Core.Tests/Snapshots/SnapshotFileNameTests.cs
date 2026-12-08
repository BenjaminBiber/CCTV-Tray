using CctvTray.Core.Snapshots;

namespace CctvTray.Core.Tests.Snapshots;

public sealed class SnapshotFileNameTests
{
    private static readonly DateTime Taken = new(2026, 12, 8, 14, 3, 27);

    private static bool None(string _) => false;

    [Fact]
    public void NameAndTime_FormNameWithPng() =>
        Assert.Equal("Ziegen_2026-12-08_14-03-27.png", SnapshotFileName.Create("Ziegen", Taken, None));

    [Fact]
    public void InvalidCharacters_BecomeUnderscore() =>
        Assert.Equal("A_B_C_2026-12-08_14-03-27.png", SnapshotFileName.Create("A/B:C", Taken, None));

    [Theory]
    [InlineData("a\\b*c?d\"e<f>g|h", "a_b_c_d_e_f_g_h")]
    [InlineData("  Stall  ", "Stall")]
    [InlineData("", "Kamera")]
    [InlineData("...", "Kamera")]
    public void Sanitize_HandlesSpecialCases(string name, string expected) =>
        Assert.Equal(expected, SnapshotFileName.Sanitize(name));

    [Fact]
    public void Collision_AppendsTwo()
    {
        var taken = new HashSet<string> { "Ziegen_2026-12-08_14-03-27.png" };
        Assert.Equal("Ziegen_2026-12-08_14-03-27_2.png", SnapshotFileName.Create("Ziegen", Taken, taken.Contains));
    }

    [Fact]
    public void SecondCollision_AppendsThree()
    {
        var taken = new HashSet<string> { "Ziegen_2026-12-08_14-03-27.png", "Ziegen_2026-12-08_14-03-27_2.png" };
        Assert.Equal("Ziegen_2026-12-08_14-03-27_3.png", SnapshotFileName.Create("Ziegen", Taken, taken.Contains));
    }
}
