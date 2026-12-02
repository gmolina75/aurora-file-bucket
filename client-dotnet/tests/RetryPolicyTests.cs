using System.Net;
using AuroraFileBucket.Client.Protocol;
using Xunit;

namespace AuroraFileBucket.Client.Tests;

/// <summary>
/// Retry rules of PROTOCOL §4.4: which statuses are replayed, which abort the
/// transfer, and how the backoff grows.
/// </summary>
public sealed class RetryPolicyTests
{
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public void Transient_Failures_Are_Retried(HttpStatusCode statusCode)
    {
        Assert.True(RetryPolicy.IsRetryable(statusCode));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Conflict)]
    public void Other_Failures_Are_Not_Retried(HttpStatusCode statusCode)
    {
        Assert.False(RetryPolicy.IsRetryable(statusCode));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Conflict)]
    public void Data_Errors_Abort_The_Transfer(HttpStatusCode statusCode)
    {
        Assert.True(RetryPolicy.IsFatal(statusCode, null));
        Assert.True(RetryPolicy.IsFatal(statusCode, "chunk_hash_mismatch"));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public void Transient_Failures_Are_Not_Fatal(HttpStatusCode statusCode)
    {
        Assert.False(RetryPolicy.IsFatal(statusCode, null));
    }

    [Fact]
    public void The_Backoff_Ladder_Grows_Exponentially()
    {
        Assert.Equal(
            new[] { 1d, 2d, 4d, 8d, 16d },
            RetryPolicy.BackoffLadder.Select(delay => delay.TotalSeconds));

        // Without jitter the delay is exactly the base delay.
        Assert.Equal(1d, RetryPolicy.BackoffDelay(1, 0).TotalSeconds);
        Assert.Equal(16d, RetryPolicy.BackoffDelay(5, 0).TotalSeconds);
    }

    [Fact]
    public void The_Jitter_Adds_At_Most_Half_The_Base_Delay()
    {
        var base1 = RetryPolicy.BackoffDelay(1, 0).TotalSeconds;
        var max1 = RetryPolicy.BackoffDelay(1, 0.999).TotalSeconds;

        Assert.True(max1 >= base1);
        Assert.True(max1 < base1 * 1.5);
    }

    [Fact]
    public void The_Retry_Index_Is_Clamped_To_The_Ladder()
    {
        Assert.Equal(1d, RetryPolicy.BackoffDelay(0, 0).TotalSeconds);
        Assert.Equal(16d, RetryPolicy.BackoffDelay(99, 0).TotalSeconds);
    }

    [Fact]
    public void A_Retry_After_Header_Is_Honoured_Exactly()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        response.Headers.TryAddWithoutValidation("Retry-After", "7");

        var delay = RetryPolicy.RetryAfterDelay(response, TimeSpan.FromSeconds(1));

        Assert.Equal(TimeSpan.FromSeconds(7), delay);
    }

    [Fact]
    public void Without_A_Retry_After_Header_The_Fallback_Is_Used()
    {
        using var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);

        var delay = RetryPolicy.RetryAfterDelay(response, TimeSpan.FromSeconds(3));

        Assert.Equal(TimeSpan.FromSeconds(3), delay);
    }
}
