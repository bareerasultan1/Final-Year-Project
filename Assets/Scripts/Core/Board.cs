using System;

namespace FourSquare.Core
{
    // A square on the 15 x 15 board grid. Origin is the top-left corner and y grows downwards.
    public readonly struct BoardCell : IEquatable<BoardCell>
    {
        public readonly int X;
        public readonly int Y;

        public BoardCell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(BoardCell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is BoardCell other && Equals(other);
        public override int GetHashCode() => X * 31 + Y;
        public override string ToString() => $"({X}, {Y})";
    }

    // Board layout. Colors are numbered clockwise: 0 Red, 1 Green, 2 Yellow, 3 Blue.
    // Track squares are numbered 0-51 clockwise, starting at Red's start square.
    public static class Board
    {
        public const int Colors = 4;
        public const int TokensPerPlayer = 4;
        public const int TokenCount = Colors * TokensPerPlayer;
        public const int TrackLength = 52;
        public const int SegmentLength = 13;
        public const int LaneLength = 5;

        // How far along the track, from a color's start, that color's lane entrance is.
        public const int EntranceOffset = 50;
        private const int StarOffset = 8;

        // Red's part of the track. The other three parts are clockwise rotations of it.
        private static readonly BoardCell[] RedSegment =
        {
            new(1, 6), new(2, 6), new(3, 6), new(4, 6), new(5, 6),
            new(6, 5), new(6, 4), new(6, 3), new(6, 2), new(6, 1),
            new(6, 0), new(7, 0), new(8, 0)
        };

        public static int Owner(int token) => token / TokensPerPlayer;
        public static int FirstToken(int color) => color * TokensPerPlayer;

        public static int Wrap(int square) => (square % TrackLength + TrackLength) % TrackLength;
        public static int StartSquare(int color) => color * SegmentLength;
        public static int EntranceSquare(int color) => Wrap(StartSquare(color) + EntranceOffset);

        // Squares from the color's start to this square, going forwards.
        public static int Relative(int color, int square) => Wrap(square - StartSquare(color));

        public static bool IsStartSquare(int square) => Wrap(square) % SegmentLength == 0;
        public static bool IsStarSquare(int square) => Wrap(square) % SegmentLength == StarOffset;
        public static bool IsSafeSquare(int square) => IsStartSquare(square) || IsStarSquare(square);

        // Each arm has two track rows with the lane between them. On a roll of 1 a level 3 token may
        // jump straight across the lane to the matching square of the other row. The three squares
        // at the end of the arm (the outermost row) have no partner.
        // `arm` is the color whose lane runs through the arm; `incoming` is true on the row that
        // leads towards that color's lane entrance.
        public static bool TryJumpPartner(int square, out int partner, out int arm, out bool incoming)
        {
            square = Wrap(square);
            int offset = square % SegmentLength;
            int segment = square / SegmentLength;
            partner = -1;
            arm = -1;
            incoming = false;
            if (offset <= 4)
                arm = segment;
            else if (offset <= 9)
            {
                arm = (segment + 1) % Colors;
                incoming = true;
            }
            else
                return false;

            partner = Wrap(StartSquare(arm) + 48 - Relative(arm, square));
            return true;
        }

        public static BoardCell TrackCell(int square)
        {
            square = Wrap(square);
            return Rotate(RedSegment[square % SegmentLength], square / SegmentLength);
        }

        public static BoardCell LaneCell(int color, int index) => Rotate(new BoardCell(1 + index, 7), color);
        public static BoardCell FinishCell(int color) => Rotate(new BoardCell(6, 7), color);

        public static BoardCell Rotate(BoardCell cell, int turns)
        {
            for (int i = 0; i < turns; i++)
                cell = new BoardCell(14 - cell.Y, cell.X);
            return cell;
        }
    }
}
