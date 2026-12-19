using Match3PvP.Core;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Local persistence adapter for PlayerProfileData using PlayerPrefs JSON (WebGL + Android + Desktop safe).
    /// Post-MVP Cloud Save can swap behind this seam without touching Core/ or UI/.
    /// </summary>
    public static class PlayerProfileStore
    {
        private const string ProfilePrefsKey = "Match3PvP.PlayerProfile.v1";

        private static PlayerProfileData _cached;

        public static PlayerProfileData Current
        {
            get
            {
                if (_cached == null)
                {
                    _cached = Load();
                }

                return _cached;
            }
        }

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

                            _cached = loaded;
                            return _cached;
                        }
                    }
                    catch
                    {
                        // Corrupt local string falls back safely to a clean default profile.
                    }
                }
            }

            _cached = new PlayerProfileData();
            return _cached;
        }

        public static void Save()
        {
            if (_cached == null)
            {
                return;
            }

            string json = JsonUtility.ToJson(_cached);
            PlayerPrefs.SetString(ProfilePrefsKey, json);
            PlayerPrefs.Save();
        }

        public static TrophyChangeResult RecordMatchOutcome(int winnerPlayerIndex, int humanPlayerIndex = 0)
        {
            TrophyChangeResult result = PlayerProfileRules.ApplyMatchOutcome(Current, winnerPlayerIndex, humanPlayerIndex);
            Save();
            return result;
        }

        public static void ResetProfile()
        {
            _cached = new PlayerProfileData();
            Save();
        }
    }
}
