using AuroraFileBucket.Client.Transfer;
using Xunit;

namespace AuroraFileBucket.Client.Tests;

/// <summary>
/// Chunk geometry of PROTOCOL §4.3. Mirrors the Python scenarios in
/// <c>client-python/tests/test_chunking.py</c> so both clients are known-equivalent.
/// </summary>
public sealed class ChunkPlanTests
{
    private const int MiB = 1024 * 1024;

    public static TheoryData<long, int, int, int> Cases => new()
    {
        { 1, 4 * MiB, 1, 1 },
        { 4 * MiB, 4 * MiB, 1, 4 * MiB },
        { 4 * MiB + 1, 4 * MiB, 2, 1 },
        { 9 * MiB, 4 * MiB, 3, 1 * MiB },
        { 100 * MiB, 16 * MiB, 7, 4 * MiB },
        { 107374182400, 16 * MiB, 6400, 16 * MiB },
        { 10_000, 4 * MiB, 1, 10_000 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void TotalParts_Matches_The_Ceiling_Division(long totalBytes, int chunkSize, int expectedParts, int _)
    {
        Assert.Equal(expectedParts, ChunkPlan.TotalParts(totalBytes, chunkSize));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Parts_Tile_The_File_Without_Gaps_Or_Overlaps(long totalBytes, int chunkSize, int expectedParts, int expectedLastSize)
    {
        var parts = ChunkPlan.DescribeAll(totalBytes, chunkSize).ToList();

        Assert.Equal(expectedParts, parts.Count);
        Assert.Equal(0, parts[0].Offset);
        Assert.Equal(expectedLastSize, parts[^1].Length);

        // The parts cover the file exactly.
        Assert.Equal(totalBytes, parts.Sum(part => (long)part.Length));

        for (int index = 0; index < parts.Count; index++)
        {
            Assert.Equal(index + 1, parts[index].PartNumber);
            Assert.Equal((long)index * chunkSize, parts[index].Offset);
            Assert.InRange(parts[index].Length, 1, chunkSize);
        }

        foreach (var (previous, current) in parts.Zip(parts.Skip(1)))
        {
            Assert.Equal(previous.EndOffset, current.Offset);
        }
    }

    [Fact]
    public void Last_Part_Is_The_Short_One()
    {
        var sizes = ChunkPlan.DescribeAll(9 * MiB, 4 * MiB).Select(part => part.Length).ToArray();

        Assert.Equal(new[] { 4 * MiB, 4 * MiB, 1 * MiB }, sizes);
    }

    [Fact]
    public void TotalParts_Is_The_Ceiling_Division()
    {
        for (long totalBytes = 1; totalBytes < 40; totalBytes++)
        {
            const int chunkSize = 7;

            // An independent formulation of the ceiling: the remainder adds one part.
            long expected = totalBytes / chunkSize + (totalBytes % chunkSize == 0 ? 0 : 1);

            Assert.Equal(expected, ChunkPlan.TotalParts(totalBytes, chunkSize));
        }
    }

    [Fact]
    public void Describe_Agrees_With_The_Whole_Plan()
    {
        var parts = ChunkPlan.DescribeAll(9 * MiB, 4 * MiB).ToList();

        foreach (var part in parts)
        {
            var described = ChunkPlan.Describe(9 * MiB, 4 * MiB, part.PartNumber);
            Assert.Equal(part.Offset, described.Offset);
            Assert.Equal(part.Length, described.Length);
        }
    }

    [Fact]
    public void Invalid_Inputs_Are_Rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.TotalParts(0, 4 * MiB));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.TotalParts(10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.Describe(9 * MiB, 4 * MiB, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChunkPlan.Describe(9 * MiB, 4 * MiB, 4));
    }
}
