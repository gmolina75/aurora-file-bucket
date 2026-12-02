using AuroraFileBucket.Client.Transfer;
using Xunit;

namespace AuroraFileBucket.Client.Tests;

/// <summary>
/// Compression decisions of PROTOCOL §4.3: the 95 % adaptive cutoff and the
/// 8 % compressibility probe.
/// </summary>
public sealed class CompressionPolicyTests
{
    [Fact]
    public void A_Chunk_That_Shrinks_By_More_Than_5_Percent_Is_Sent_Compressed()
    {
        const long raw = 1_000_000;

        Assert.False(CompressionPolicy.ShouldSendUncompressed(raw, 900_000));
        Assert.True(CompressionPolicy.ShouldSendCompressed(raw, 900_000));
    }

    [Fact]
    public void A_Chunk_That_Only_Shrinks_By_Less_Than_5_Percent_Is_Sent_Uncompressed()
    {
        const long raw = 1_000_000;

        Assert.True(CompressionPolicy.ShouldSendUncompressed(raw, 960_000));
        Assert.False(CompressionPolicy.ShouldSendCompressed(raw, 960_000));
    }

    [Fact]
    public void The_Cutoff_Is_Exactly_95_Percent()
    {
        const long raw = 1_000_000;

        // 95 % exactly is still accepted as compressed; one byte more is not.
        Assert.False(CompressionPolicy.ShouldSendUncompressed(raw, 950_000));
        Assert.True(CompressionPolicy.ShouldSendUncompressed(raw, 950_001));
    }

    [Fact]
    public void The_Probe_Disables_Compression_Below_8_Percent_Reduction()
    {
        const long raw = 2_000_000;

        // 8 % reduction: exactly at the threshold, compression pays off.
        Assert.True(CompressionPolicy.IsSessionCompressionWorthwhile(raw, 1_840_000));

        // 7 % reduction: not enough, compression is disabled for the session.
        Assert.False(CompressionPolicy.IsSessionCompressionWorthwhile(raw, 1_860_000));
    }

    [Fact]
    public void The_Probe_Accepts_Incompressible_Data_Only_Through_The_Threshold()
    {
        const long raw = 2_000_000;

        Assert.False(CompressionPolicy.IsSessionCompressionWorthwhile(raw, raw));
        Assert.True(CompressionPolicy.IsSessionCompressionWorthwhile(raw, raw / 2));
    }

    [Fact]
    public void The_Reduction_Ratio_Is_Expressed_As_A_Fraction()
    {
        Assert.Equal(0.5, CompressionPolicy.ReductionRatio(1000, 500), 5);
        Assert.Equal(0.0, CompressionPolicy.ReductionRatio(1000, 1000), 5);
        Assert.Equal(1.0, CompressionPolicy.ReductionRatio(1000, 0), 5);
    }

    [Fact]
    public void Invalid_Inputs_Are_Rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressionPolicy.ShouldSendUncompressed(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressionPolicy.ShouldSendUncompressed(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressionPolicy.IsSessionCompressionWorthwhile(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => CompressionPolicy.ReductionRatio(0, 1));
    }
}
