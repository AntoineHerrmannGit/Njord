using Njord.Domain.CorporateActions;
using static Njord.Domain.Tests.CorporateActions.CorporateActionSamples;

namespace Njord.Domain.Tests.CorporateActions;

public sealed class ShareRatioTests
{
    [Fact]
    public void Ratio_applies_to_long_and_short_positions()
    {
        var ratio = new ShareRatio(4, 1);

        Assert.Equal(Q(400m), ratio.Apply(Q(100m)));
        Assert.Equal(Q(-400m), ratio.Apply(Q(-100m)));
        Assert.Equal(4m, ratio.Value);
        Assert.Equal("4:1", ratio.ToString());
    }

    [Fact]
    public void Fractions_are_kept_to_the_quantity_scale_and_rounded_towards_zero()
    {
        var oneForThree = new ShareRatio(1, 3);

        Assert.Equal(Q(33.333333m), oneForThree.Apply(Q(100m)));
        Assert.Equal(Q(-33.333333m), oneForThree.Apply(Q(-100m)));
    }

    [Fact]
    public void Ratio_needs_positive_numbers()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShareRatio(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShareRatio(1, -1));
    }
}
