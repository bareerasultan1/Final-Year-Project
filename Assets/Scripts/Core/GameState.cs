using System;
using System.Collections.Generic;

namespace FourSquare.Core
{
    public enum Zone { Base, Track, Lane, Finished }

    // Where one token is. Square is the track square (0-51) on the track, or the lane index (0-4) in a lane.
    public readonly struct TokenState : IEquatable<TokenState>
    {
        public readonly Zone Zone;
        public readonly int Square;
        public readonly int LaneColor;

        // Squares this token has moved since it last left its base, counting backward moves too.
        public readonly int Travelled;

        // Set when the token moved back over its own lane entrance. It may not enter its lane
        // until it has gone past the entrance once more.
        public readonly bool LaneClosed;

        private TokenState(Zone zone, int square, int laneColor, int travelled, bool laneClosed = false)
        {
            Zone = zone;
            Square = square;
            LaneColor = laneColor;
            Travelled = travelled;
            LaneClosed = laneClosed;
        }

        public static TokenState AtBase => new(Zone.Base, -1, -1, 0);

        public static TokenState OnTrack(int square, int travelled, bool laneClosed = false) =>
            new(Zone.Track, Board.Wrap(square), -1, travelled, laneClosed);
        public static TokenState InLane(int color, int index, int travelled) => new(Zone.Lane, index, color, travelled);
        public static TokenState Done(int color, int travelled) => new(Zone.Finished, -1, color, travelled);

        public BoardCell Cell => Zone switch
        {
            Zone.Track => Board.TrackCell(Square),
            Zone.Lane => Board.LaneCell(LaneColor, Square),
            Zone.Finished => Board.FinishCell(LaneColor),
            _ => throw new InvalidOperationException("A token in its base is not on the board.")
        };

        public bool Equals(TokenState other) =>
            Zone == other.Zone && Square == other.Square && LaneColor == other.LaneColor &&
            Travelled == other.Travelled && LaneClosed == other.LaneClosed;

        public override bool Equals(object obj) => obj is TokenState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Zone, Square, LaneColor, Travelled, LaneClosed);

        public override string ToString() => Zone switch
        {
            Zone.Track => $"Track {Square} ({Travelled} travelled{(LaneClosed ? ", lane closed" : "")})",
            Zone.Lane => $"Lane {LaneColor}:{Square} ({Travelled} travelled)",
            _ => Zone.ToString()
        };
    }

    // The whole match: every token and its level, each player's score, and who has finished.
    public sealed class GameState
    {
        public readonly TokenState[] Tokens = new TokenState[Board.TokenCount];

        // Each token has its own level. A killed token goes back to level 1.
        public readonly int[] Levels = new int[Board.TokenCount];

        public readonly int[] Scores = new int[Board.Colors];
        public readonly bool[] Seated = new bool[Board.Colors];

        // Players in the order they got all four tokens home.
        public readonly List<int> FinishOrder = new();

        public GameState() : this(0, 1, 2, 3) { }

        public GameState(params int[] seats) => Reset(seats);

        public void Reset(params int[] seats)
        {
            Array.Clear(Scores, 0, Scores.Length);
            Array.Clear(Seated, 0, Seated.Length);
            FinishOrder.Clear();
            for (int i = 0; i < Levels.Length; i++)
                Levels[i] = 1;
            foreach (int seat in seats)
                Seated[seat] = true;
            for (int i = 0; i < Tokens.Length; i++)
                Tokens[i] = TokenState.AtBase;
        }

        public int HighestLevel(int color)
        {
            int highest = 1;
            for (int i = Board.FirstToken(color); i < Board.FirstToken(color + 1); i++)
                if (Levels[i] > highest)
                    highest = Levels[i];
            return highest;
        }

        public bool HasFinished(int color)
        {
            for (int i = Board.FirstToken(color); i < Board.FirstToken(color + 1); i++)
                if (Tokens[i].Zone != Zone.Finished)
                    return false;
            return true;
        }

        public int PlayersStillPlaying
        {
            get
            {
                int count = 0;
                for (int color = 0; color < Board.Colors; color++)
                    if (Seated[color] && !HasFinished(color))
                        count++;
                return count;
            }
        }

        public int CountOnSquare(int color, int square)
        {
            int count = 0;
            for (int i = Board.FirstToken(color); i < Board.FirstToken(color + 1); i++)
                if (Tokens[i].Zone == Zone.Track && Tokens[i].Square == square)
                    count++;
            return count;
        }

        // Exactly two tokens of one color on a square that is neither a start nor a star.
        public bool IsBlockade(int square, int color) =>
            !Board.IsSafeSquare(square) && CountOnSquare(color, Board.Wrap(square)) == 2;

        public bool IsBlockedFor(int mover, int square)
        {
            for (int color = 0; color < Board.Colors; color++)
                if (color != mover && IsBlockade(square, color))
                    return true;
            return false;
        }

        // The next seated player after `current` who still has tokens to bring home.
        public int NextPlayer(int current)
        {
            for (int k = 1; k <= Board.Colors; k++)
            {
                int color = (current + k) % Board.Colors;
                if (Seated[color] && !HasFinished(color))
                    return color;
            }
            return current;
        }
    }
}
