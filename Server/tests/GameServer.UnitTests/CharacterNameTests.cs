using TranKyLoanThe.GameServer.Core;
using TranKyLoanThe.GameServer.Modules.Character;
using Xunit;

namespace TranKyLoanThe.GameServer.Tests.UnitTests;

public class CharacterNameTests
{
    [Fact]
    public void NormalizesCombiningMarksBeforeValidation()
    {
        Assert.Equal("Ánh", CharacterName.Validate(" A\u0301nh "));
    }

    [Theory]
    [InlineData(null, "invalid_char")]
    [InlineData("x y", "invalid_char")]
    [InlineData("0123456", "input_length_over")]
    public void RejectsInvalidNames(string? name, string code)
    {
        Assert.Equal(code, Assert.Throws<GameFault>(() => CharacterName.Validate(name)).Code);
    }
}
