using Tetris.Core.Model;

namespace Tetris.Core.Rules;

public sealed class Bag7Randomizer : IPieceGenerator
{
    private static readonly PieceType[] AllPieces =
    [
        PieceType.I,
        PieceType.O,
        PieceType.T,
        PieceType.S,
        PieceType.Z,
        PieceType.J,
        PieceType.L,
    ];

    private readonly PieceType[] _bag = new PieceType[7];
    private int _index = 7;
    private DeterministicRng _rng;

    public Bag7Randomizer(uint seed)
    {
        _rng = new DeterministicRng(seed);
    }

    public PieceType Next()
    {
        if (_index >= _bag.Length)
        {
            Refill();
        }

        return _bag[_index++];
    }

    private void Refill()
    {
        Array.Copy(AllPieces, _bag, AllPieces.Length);
        for (var i = _bag.Length - 1; i > 0; i--)
        {
            var j = _rng.NextInt(i + 1);
            (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
        }

        _index = 0;
    }
}
