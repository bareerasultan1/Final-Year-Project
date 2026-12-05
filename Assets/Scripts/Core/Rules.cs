using System;
using System.Collections.Generic;

namespace FourSquare.Core
{
    public enum MoveKind
    {
        Forward,

        // Pass the lane entrance and go round the board again, to reach the next level.
        // At the top level the token just goes round again ("Continue").
        NextLevel,

        Backward,

        // Level 3: on a roll of 1, jump straight across an arm to the other track row.
        Sideways,

        // Level 5 and up: turn into another color's lane to finish through it.
        OtherLane
    }

    public sealed class Move
    {
        public int Token;
        public int Die;
        public MoveKind Kind;
        public TokenState To;

        // Where the token is after each square of the move. The last entry equals To.
        public readonly List<TokenState> Path = new();

        // Opponent tokens sent back to base by this move.
        public readonly List<int> Kills = new();

        public bool EntersLane;

        public override string ToString() => $"{Kind} token {Token} by {Die} to {To}";
    }

    public struct MoveResult
    {
        public int Kills;
        public bool Finished;
        public bool PlayerFinished;
        public bool LevelledUp;

        // "Continue" at level 7: one more lap round the board.
        public bool ExtraLap;

        // Points this move earned for the mover.
        public int Points;

        // A kill or bringing a token home earns another roll.
        public bool EarnsExtraRoll => Kills > 0 || Finished;
    }

    // One level's extra moves. A token on level N may use modules 1 to N.
    public interface IRuleModule
    {
        void AddMoves(GameState state, int token, int die, List<Move> moves);
    }

    // Points for each scoring event. Being killed costs nothing.
    [Serializable]
    public sealed class ScoreTable
    {
        // A level-up earns this times the new level.
        public int LevelUpPerLevel = 10;

        // Points for bringing a token home on level 1 to 7.
        public int[] FinishByLevel = { 10, 15, 25, 35, 50, 65, 85 };

        // Each extra lap a level 7 token makes ("Continue").
        public int ExtraLap = 15;

        // Per token killed.
        public int Kill = 10;
        public int StarKill = 15;
        public int LaneKill = 25;

        // The first player to get all four tokens home.
        public int FirstHome = 100;

        public int FinishPoints(int level)
        {
            if (FinishByLevel == null || FinishByLevel.Length == 0)
                return 0;
            int index = Math.Max(0, Math.Min(level, FinishByLevel.Length) - 1);
            return FinishByLevel[index];
        }

        public int KillPoints(TokenState victim)
        {
            if (victim.Zone == Zone.Lane)
                return LaneKill;
            return victim.Zone == Zone.Track && Board.IsStarSquare(victim.Square) ? StarKill : Kill;
        }
    }

    public sealed class Rules
    {
        public const int MaxLevel = 7;

        public readonly ScoreTable Scores;

        public Rules(ScoreTable scores = null) => Scores = scores ?? new ScoreTable();

        // Level 4 adds no moves (it changes where kills happen, see StarKillRules).
        private readonly IRuleModule[] levels =
            { new ClassicRules(), new BackwardRules(), new SidewaysRules(), null, new OppositeLaneRules(), new AnyLaneRules() };

        public List<Move> LegalMoves(GameState state, int token, int die)
        {
            var moves = new List<Move>();
            int level = state.Levels[token];
            for (int i = 0; i < level && i < levels.Length; i++)
            {
                levels[i]?.AddMoves(state, token, die, moves);

                // Any token may go round again instead of entering its lane, to reach the next level.
                if (i == 0 && moves.Count > 0 && moves[0].EntersLane &&
                    Movement.TryWalk(state, token, die, MoveKind.NextLevel, out Move nextLevel))
                    moves.Add(nextLevel);
            }
            return moves;
        }

        public bool CanMove(GameState state, int token, int die) => LegalMoves(state, token, die).Count > 0;

        public MoveResult Apply(GameState state, Move move)
        {
            var result = new MoveResult();
            int player = Board.Owner(move.Token);
            state.Tokens[move.Token] = move.To;

            foreach (int victim in move.Kills)
            {
                result.Points += Scores.KillPoints(state.Tokens[victim]);
                state.Tokens[victim] = TokenState.AtBase;
                state.Levels[victim] = 1;
                result.Kills++;
            }

            if (move.Kind == MoveKind.NextLevel)
            {
                if (state.Levels[move.Token] < MaxLevel)
                {
                    state.Levels[move.Token]++;
                    result.LevelledUp = true;
                    result.Points += Scores.LevelUpPerLevel * state.Levels[move.Token];
                }
                else
                {
                    result.ExtraLap = true;
                    result.Points += Scores.ExtraLap;
                }
            }

            if (move.To.Zone == Zone.Finished)
            {
                result.Finished = true;
                result.Points += Scores.FinishPoints(state.Levels[move.Token]);
            }

            if (state.HasFinished(player) && !state.FinishOrder.Contains(player))
            {
                state.FinishOrder.Add(player);
                result.PlayerFinished = true;
                if (state.FinishOrder.Count == 1)
                    result.Points += Scores.FirstHome;
            }

            state.Scores[player] += result.Points;
            return result;
        }
    }

    // Level 1: the classic rules.
    public sealed class ClassicRules : IRuleModule
    {
        public void AddMoves(GameState state, int token, int die, List<Move> moves)
        {
            if (Movement.TryWalk(state, token, die, MoveKind.Forward, out Move move))
                moves.Add(move);
        }
    }

    // Level 2: a token on the track may also move backward, but never back past its own start
    // and never inside a lane.
    public sealed class BackwardRules : IRuleModule
    {
        public void AddMoves(GameState state, int token, int die, List<Move> moves)
        {
            if (Movement.TryWalk(state, token, die, MoveKind.Backward, out Move move))
                moves.Add(move);
        }
    }

    // Level 3: on a roll of exactly 1, a token may jump across an arm. It may jump over a
    // blockade (the lane lies between the rows) and kills what it lands on.
    public sealed class SidewaysRules : IRuleModule
    {
        public void AddMoves(GameState state, int token, int die, List<Move> moves)
        {
            if (Movement.TryJump(state, token, die, out Move move))
                moves.Add(move);
        }
    }

    // Level 5: a token may also finish through the diagonally opposite color's lane. It may turn in
    // the first time it reaches that lane; no full lap is needed. Passing it is not a level-up.
    public sealed class OppositeLaneRules : IRuleModule
    {
        public void AddMoves(GameState state, int token, int die, List<Move> moves)
        {
            int opposite = (Board.Owner(token) + 2) % Board.Colors;
            if (Movement.TryWalk(state, token, die, MoveKind.OtherLane, out Move move, opposite) && move.EntersLane)
                moves.Add(move);
        }
    }

    // Level 6: a token may finish through any color's lane. Level 5 already covers the opposite
    // lane, so this adds the two side lanes. The same rules apply: no lap needed, no level-up.
    public sealed class AnyLaneRules : IRuleModule
    {
        public void AddMoves(GameState state, int token, int die, List<Move> moves)
        {
            int color = Board.Owner(token);
            foreach (int side in new[] { (color + 1) % Board.Colors, (color + 3) % Board.Colors })
                if (Movement.TryWalk(state, token, die, MoveKind.OtherLane, out Move move, side) && move.EntersLane)
                    moves.Add(move);
        }
    }

    // Level 4: a token on level 4 or higher kills on star squares too, every opponent token
    // there (two tokens on a star are never a blockade). Start squares stay safe.
    public static class StarKillRules
    {
        public const int Level = 4;

        public static bool CanKillOn(GameState state, int token, int square) =>
            !Board.IsSafeSquare(square) || (Board.IsStarSquare(square) && state.Levels[token] >= Level);
    }

    // Level 7: a token on level 7 kills inside any lane by landing exactly on a token there.
    // A lane's owner may also kill visitors in its own lane. Finished tokens are never killed.
    public static class LaneKillRules
    {
        public const int Level = 7;

        public static bool CanKillInLane(GameState state, int token, int laneColor) =>
            state.Levels[token] >= Level || laneColor == Board.Owner(token);
    }

    internal static class Movement
    {
        // A token must have travelled at least this far before it may enter its own lane.
        public const int LapLength = Board.EntranceOffset;

        // Walks a token one square at a time. Fails if the move is not allowed.
        public static bool TryWalk(GameState state, int token, int die, MoveKind kind, out Move move,
            int otherLane = -1)
        {
            move = null;
            int color = Board.Owner(token);
            TokenState current = state.Tokens[token];
            var walk = new Move { Token = token, Die = die, Kind = kind };

            if (current.Zone == Zone.Base)
            {
                // An opponent's blockade can never stand on a start square, so a 6 always lets a token out.
                if (kind != MoveKind.Forward || die != 6)
                    return false;
                current = TokenState.OnTrack(Board.StartSquare(color), 0);
                walk.Path.Add(current);
            }
            else
            {
                for (int hop = 0; hop < die; hop++)
                {
                    if (!TryHop(color, current, kind, otherLane, out TokenState next))
                        return false;
                    if (next.Zone == Zone.Lane && current.Zone == Zone.Track)
                        walk.EntersLane = true;
                    // Nobody may pass an opponent's blockade. A backward move may stop on one.
                    bool last = hop == die - 1;
                    if (next.Zone == Zone.Track && state.IsBlockedFor(color, next.Square) &&
                        !(last && kind == MoveKind.Backward))
                        return false;
                    current = next;
                    walk.Path.Add(current);
                }
            }

            walk.To = current;
            AddKills(state, color, walk);
            move = walk;
            return true;
        }

        public static bool TryJump(GameState state, int token, int die, out Move move)
        {
            move = null;
            int color = Board.Owner(token);
            TokenState from = state.Tokens[token];
            if (die != 1 || from.Zone != Zone.Track ||
                !Board.TryJumpPartner(from.Square, out int target, out int arm, out bool incoming))
                return false;

            // Jumping out of the row that leads to its own lane skips the lane entrance.
            // A token may only do that once it has completed a lap.
            bool skipsOwnEntrance = arm == color && incoming;
            if (skipsOwnEntrance && from.Travelled < LapLength)
                return false;
            if (state.IsBlockedFor(color, target))
                return false;

            // Only the one square of the jump counts towards the lap, not the squares skipped.
            var to = TokenState.OnTrack(target, from.Travelled + 1, from.LaneClosed && !skipsOwnEntrance);
            var jump = new Move { Token = token, Die = die, Kind = MoveKind.Sideways, To = to };
            jump.Path.Add(to);
            AddKills(state, color, jump);
            move = jump;
            return true;
        }

        private static void AddKills(GameState state, int color, Move move)
        {
            TokenState at = move.To;
            if (at.Zone == Zone.Lane)
            {
                if (!LaneKillRules.CanKillInLane(state, move.Token, at.LaneColor))
                    return;
                for (int i = 0; i < state.Tokens.Length; i++)
                {
                    TokenState other = state.Tokens[i];
                    if (Board.Owner(i) != color && other.Zone == Zone.Lane &&
                        other.LaneColor == at.LaneColor && other.Square == at.Square)
                        move.Kills.Add(i);
                }
                return;
            }

            // Tokens on a safe square, or sharing a blockade the mover stopped on, are not killed.
            if (at.Zone != Zone.Track || !StarKillRules.CanKillOn(state, move.Token, at.Square) ||
                state.IsBlockedFor(color, at.Square))
                return;
            for (int i = 0; i < state.Tokens.Length; i++)
            {
                TokenState other = state.Tokens[i];
                if (Board.Owner(i) != color && other.Zone == Zone.Track && other.Square == at.Square)
                    move.Kills.Add(i);
            }
        }

        private static bool TryHop(int color, TokenState from, MoveKind kind, int otherLane, out TokenState next)
        {
            next = from;
            int travelled = from.Travelled + 1;
            switch (from.Zone)
            {
                case Zone.Track when kind == MoveKind.Backward:
                    // A token may not go back past its own start.
                    if (Board.Relative(color, from.Square) == 0)
                        return false;
                    bool backOverEntrance = from.Square == Board.Wrap(Board.EntranceSquare(color) + 1);
                    next = TokenState.OnTrack(from.Square - 1, travelled, from.LaneClosed || backOverEntrance);
                    return true;
                case Zone.Track when kind == MoveKind.OtherLane && from.Square == Board.EntranceSquare(otherLane):
                    next = TokenState.InLane(otherLane, 0, travelled);
                    return true;
                case Zone.Track when from.Square == Board.EntranceSquare(color):
                    bool mayEnter = !from.LaneClosed && from.Travelled >= LapLength;
                    // Going on past the entrance opens the lane again for the next time round.
                    next = kind == MoveKind.Forward && mayEnter
                        ? TokenState.InLane(color, 0, travelled)
                        : TokenState.OnTrack(from.Square + 1, travelled);
                    return true;
                case Zone.Track:
                    next = TokenState.OnTrack(from.Square + 1, travelled, from.LaneClosed);
                    return true;
                case Zone.Lane when kind == MoveKind.Forward || kind == MoveKind.OtherLane:
                    // A token in another color's lane finishes in the center from that side.
                    next = from.Square == Board.LaneLength - 1
                        ? TokenState.Done(from.LaneColor, travelled)
                        : TokenState.InLane(from.LaneColor, from.Square + 1, travelled);
                    return true;
                default:
                    return false;
            }
        }
    }
}
