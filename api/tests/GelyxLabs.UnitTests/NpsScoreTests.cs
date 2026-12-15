using GelyxLabs.Application.Features.Nps;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class NpsScoreTests
{
    [Fact]
    public void Calculate_SubtractsTheDetractorPercentageFromThePromoters()
    {
        // 2 promoters, 1 passive, 1 detractor -> 50% - 25% = 25.
        Assert.Equal(25, NpsScore.Calculate([10, 9, 8, 3]));
    }

    [Fact]
    public void Calculate_ReturnsNegativeWhenDetractorsDominate()
    {
        Assert.Equal(-100, NpsScore.Calculate([0, 5, 6]));
    }

    [Fact]
    public void Calculate_ReturnsZeroWithoutAnswers()
    {
        Assert.Equal(0, NpsScore.Calculate([]));
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(9, true)]
    [InlineData(8, false)]
    [InlineData(6, false)]
    public void Calculate_TreatsNineAndTenAsPromoters(int score, bool isPromoter)
    {
        var nps = NpsScore.Calculate([score]);
        Assert.Equal(isPromoter ? 100 : score <= 6 ? -100 : 0, nps);
    }
}
