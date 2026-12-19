using System;

namespace Match3PvP.Core
{
    /// <summary>
    /// Central tuning constants for player trophies, ELO matchmaking spread, and arena tiers.
    /// Pure C# so progression math stays deterministic and testable outside Unity.
    /// </summary>
    public static class TrophyConfig
    {
        public const int ProfileSchemaVersion = 1;
        public const int StartingTrophies = 0;
        public const int MinTrophies = 0;

        public const int WinTrophyGain = 30;
        public const int LossTrophyPenalty = 20;
        public const int DrawTrophyGain = 5;

        /// <summary>
        /// Maximum trophy distance (+/-) when matching a bot opponent to the player's current trophies.
        /// </summary>
        public const int BotMatchmakingSpread = 60;

        public static int GetArenaNumber(int trophies)
        {
            if (trophies < 300) return 1;
            if (trophies < 600) return 2;
            if (trophies < 1000) return 3;
            if (trophies < 1500) return 4;
            return 5;
        }
    }

    /// <summary>
    /// Serializable player progression variables (trophies, record, display name).
    /// Stored via PlayerProfileStore in View/ (or Cloud Save post-MVP).
    /// </summary>
    [Serializable]
    public sealed class PlayerProfileData
    {
        public int SchemaVersion = TrophyConfig.ProfileSchemaVersion;
        public string DisplayName = "PLAYER 1";
        public int Trophies = TrophyConfig.StartingTrophies;
        public int HighestTrophies = TrophyConfig.StartingTrophies;
        public int Wins;
        public int Losses;
        public int Draws;

        public int ArenaNumber => TrophyConfig.GetArenaNumber(Trophies);
    }

    public readonly struct TrophyChangeResult
    {
        public int PreviousTrophies { get; }
        public int NewTrophies { get; }
        public int Delta { get; }

        public TrophyChangeResult(int previousTrophies, int newTrophies)
        {
            PreviousTrophies = previousTrophies;
            NewTrophies = newTrophies;
            Delta = newTrophies - previousTrophies;
        }
    }

    /// <summary>
    /// Pure C# trophy progression & bot-ELO matchmaking rules.
    /// </summary>
    public static class PlayerProfileRules
    {
        /// <summary>
        /// Applies a completed match outcome to the human player's profile and returns the trophy delta.
        /// winnerPlayerIndex: 0 = Player 1, 1 = Player 2, -1 = Draw.
        /// </summary>
        public static TrophyChangeResult ApplyMatchOutcome(
            PlayerProfileData profile,
            int winnerPlayerIndex,
            int humanPlayerIndex = 0)
        {
            if (profile == null)
            {
                return new TrophyChangeResult(0, 0);
            }

            int previous = profile.Trophies;
            int next = previous;

            if (winnerPlayerIndex == humanPlayerIndex)
            {
                profile.Wins++;
                next = previous + TrophyConfig.WinTrophyGain;
            }
            else if (winnerPlayerIndex == -1)
            {
                profile.Draws++;
                next = previous + TrophyConfig.DrawTrophyGain;
            }
            else
            {
                profile.Losses++;
                next = previous - TrophyConfig.LossTrophyPenalty;
                if (next < TrophyConfig.MinTrophies)
                {
                    next = TrophyConfig.MinTrophies;
                }
            }

            profile.Trophies = next;
            if (next > profile.HighestTrophies)
            {
                profile.HighestTrophies = next;
            }

            return new TrophyChangeResult(previous, next);
        }

        /// <summary>
        /// Deterministically rolls a bot opponent trophy rating close to the player's current trophies
        /// within +/- TrophyConfig.BotMatchmakingSpread (clamped >= 0).
        /// </summary>
        public static int RollMatchedBotTrophies(int playerTrophies, Random rng)
        {
            int baseTrophies = playerTrophies < TrophyConfig.MinTrophies
                ? TrophyConfig.MinTrophies
                : playerTrophies;

            if (rng == null)
            {
                return baseTrophies;
            }

            int min = baseTrophies - TrophyConfig.BotMatchmakingSpread;
            if (min < TrophyConfig.MinTrophies)
            {
                min = TrophyConfig.MinTrophies;
            }

            int max = baseTrophies + TrophyConfig.BotMatchmakingSpread;
            return rng.Next(min, max + 1);
        }
    }
}
