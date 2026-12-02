using AuroraFileBucket.Client.Transfer;
using Xunit;

namespace AuroraFileBucket.Client.Tests;

/// <summary>
/// Global token bucket of PROTOCOL §4.3. The rate is <c>Mbps * 1_000_000 / 8</c> bytes
/// per second and the capacity is one second of traffic.
/// </summary>
public sealed class TokenBucketTests
{
    [Fact]
    public void The_Rate_Is_Megabits_Per_Second_Converted_To_Bytes()
    {
        var bucket = TokenBucket.FromMbps(8);

        Assert.Equal(1_000_000, bucket.RateBytesPerSecond);
    }

    [Fact]
    public void The_Capacity_Is_One_Second_Of_Traffic()
    {
        var bucket = TokenBucket.FromMbps(1);

        Assert.Equal(125_000, bucket.CapacityBytes);
    }

    [Fact]
    public void The_Rate_Is_Never_Zero()
    {
        var bucket = TokenBucket.FromMbps(0);

        Assert.True(bucket.RateBytesPerSecond >= 1);
    }

    [Fact]
    public async Task Bytes_Within_The_Capacity_Are_Granted_Immediately()
    {
        var bucket = TokenBucket.FromMbps(100);

        var started = DateTime.UtcNow;
        await bucket.AcquireAsync(1_000_000, CancellationToken.None);
        var elapsed = DateTime.UtcNow - started;

        // 100 Mbps is 12.5 MB/s, so a megabyte is covered by the initial bucket.
        Assert.True(elapsed < TimeSpan.FromSeconds(1), $"The acquisition took {elapsed}.");
    }

    [Fact]
    public async Task Bytes_Beyond_The_Capacity_Are_Throttled()
    {
        // 8 kB/s: asking for 16 kB has to wait about a second.
        var bucket = new TokenBucket(8_000);

        var started = DateTime.UtcNow;
        await bucket.AcquireAsync(16_000, CancellationToken.None);
        var elapsed = DateTime.UtcNow - started;

        Assert.True(elapsed >= TimeSpan.FromMilliseconds(500), $"The acquisition only took {elapsed}.");
    }

    [Fact]
    public async Task The_Acquisition_Respects_The_Cancellation_Token()
    {
        var bucket = new TokenBucket(1_000);

        using var cancellation = new CancellationTokenSource();
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => bucket.AcquireAsync(10_000_000, cancellation.Token).AsTask());
    }

    [Fact]
    public void An_Invalid_Rate_Is_Rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TokenBucket(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TokenBucket(-1));
    }
}
