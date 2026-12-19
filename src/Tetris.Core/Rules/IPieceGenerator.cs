using Tetris.Core.Model;

namespace Tetris.Core.Rules;

public interface IPieceGenerator
{
    PieceType Next();
}
