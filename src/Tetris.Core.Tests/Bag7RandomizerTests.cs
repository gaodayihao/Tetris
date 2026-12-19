using Tetris.Core.Model;
using Tetris.Core.Rules;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class Bag7RandomizerTests
{
    [Fact]
    public void EverySevenPiecesContainAllUniqueTypes()
    {
        var rng = new Bag7Randomizer(12345u);
        for (var bag = 0; bag < 50; bag++)
        {
            var seen = new HashSet<PieceType>();
            for (var i = 0; i < 7; i++)
            {
                Assert.True(seen.Add(rng.Next()));
            }

            Assert.Equal(7, seen.Count);
        }
    }

    [Fact]
    public void SameSeedProducesIdenticalSequence()
    {
        var a = new Bag7Randomizer(987654u);
        var b = new Bag7Randomizer(987654u);

        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(a.Next(), b.Next());
        }
    }

    [Fact]
    public void DifferentSeedsProduceDifferentSequences()
    {
        var a = new Bag7Randomizer(1u);
        var b = new Bag7Randomizer(2u);

        var anyDiff = false;
        for (var i = 0; i < 21; i++)
        {
            if (a.Next() != b.Next())
            {
                anyDiff = true;
                break;
            }
        }

        Assert.True(anyDiff);
    }
}
