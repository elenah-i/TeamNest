using TeamNest.Helpers;

namespace TeamNest.Tests.Helpers;

/// <summary>Pure unit tests for the invite code helper.</summary>
public class InviteCodeGeneratorTests
{
    [Fact]
    public void Create_ReturnsFourCharacters_Dash_FourCharacters()
    {
        var code = InviteCodeGenerator.Create();

        Assert.Equal(9, code.Length);
        Assert.Equal('-', code[4]);
    }

    [Fact]
    public void Create_NeverUsesCharactersThatAreEasyToConfuse()
    {
        for (var i = 0; i < 200; i++)
        {
            var code = InviteCodeGenerator.Create();
            Assert.DoesNotContain('0', code);
            Assert.DoesNotContain('O', code);
            Assert.DoesNotContain('1', code);
            Assert.DoesNotContain('I', code);
            Assert.DoesNotContain('L', code);
        }
    }

    [Fact]
    public void Create_ReturnsDifferentCodes()
    {
        var codes = Enumerable.Range(0, 100).Select(_ => InviteCodeGenerator.Create()).ToHashSet();

        Assert.True(codes.Count > 95);
    }

    [Theory]
    [InlineData(" k7mx-q4tp ", "K7MX-Q4TP")]
    [InlineData("K7MX-Q4TP", "K7MX-Q4TP")]
    [InlineData(null, "")]
    public void Normalize_TrimsAndUppercases(string? typed, string expected)
    {
        Assert.Equal(expected, InviteCodeGenerator.Normalize(typed));
    }
}
