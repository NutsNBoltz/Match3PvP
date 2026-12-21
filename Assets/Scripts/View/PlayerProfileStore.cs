using Match3PvP.Core;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Local persistence adapter for PlayerProfileData using PlayerPrefs JSON (WebGL + Android + Desktop safe).
    /// Stateless (no static mutable fields) so Unity 6.7 static lifecycle checks stay clean and Domain-Reload-safe.
    /// </summary>
    public static class PlayerProfileStore
    {
        private const string ProfilePrefsKey = "Match3PvP.PlayerProfile.v1";

        public static PlayerProfileData Current => Load();

        public static PlayerProfileData Load()
        {
            if (PlayerPrefs.HasKey(ProfilePrefsKey))
            {
                string json = PlayerPrefs.GetString(ProfilePrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    try
                    {
                        PlayerProfileData loaded = JsonUtility.FromJson<PlayerProfileData>(json);
                        if (loaded != null)
                        {
                            if (loaded.Trophies < TrophyConfig.MinTrophies)
                            {
                                loaded.Trophies = TrophyConfig.MinTrophies;
                            }

                            return loaded;
                        }
                    }
                    catch
                    {
                        // Corrupt local string falls back safely to a clean default profile.
                    }
                }
            }

            return new PlayerProfileData();
        }

        public static void Save(PlayerProfileData profile)
        {
            if (profile == null)
            {
                return;
            }

            string json = JsonUtility.ToJson(profile);
            PlayerPrefs.SetString(ProfilePrefsKey, json);
            PlayerPrefs.Save();
        }

        public static TrophyChangeResult RecordMatchOutcome(int winnerPlayerIndex, int humanPlayerIndex = 0)
        {
            PlayerProfileData profile = Load();
            TrophyChangeResult result = PlayerProfileRules.ApplyMatchOutcome(profile, winnerPlayerIndex, humanPlayerIndex);
            Save(profile);
            return result;
        }

        public static void ResetProfile()
        {
            Save(new PlayerProfileData());
        }
    }
}
