using Match3PvP.Core;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// O(1) lookup asset mapping every (TokenColor, SpecialType) pair (6 x 5 = 30 pre-colored sprites)
    /// from TokenAtlas_6x5.png. Purely visual in View/; zero references from Core/.
    /// </summary>
    [CreateAssetMenu(fileName = "TokenSpriteSet", menuName = "Match3PvP/Token Sprite Set")]
    public sealed class TokenSpriteSet : ScriptableObject
    {
        public const int ColorSlots = BoardConstants.ColorCount; // 6
        public const int SpecialSlots = 5;                       // None, LineH, LineV, Bomb, Bolt
        public const int TotalSlots = ColorSlots * SpecialSlots; // 30

        [SerializeField] private Sprite[] _sprites = new Sprite[TotalSlots];

        public Sprite GetSprite(TokenColor color, SpecialType special)
        {
            if (_sprites == null || _sprites.Length < TotalSlots)
            {
                return null;
            }

            int index = GetSlotIndex(color, special);
            if (index < 0 || index >= _sprites.Length)
            {
                return null;
            }

            return _sprites[index];
        }

        public void SetSprite(TokenColor color, SpecialType special, Sprite sprite)
        {
            if (_sprites == null || _sprites.Length != TotalSlots)
            {
                _sprites = new Sprite[TotalSlots];
            }

            int index = GetSlotIndex(color, special);
            if (index >= 0 && index < _sprites.Length)
            {
                _sprites[index] = sprite;
            }
        }

        public bool ValidateAll30(out int missingCount)
        {
            missingCount = 0;
            if (_sprites == null || _sprites.Length < TotalSlots)
            {
                missingCount = TotalSlots;
                return false;
            }

            for (int i = 0; i < TotalSlots; i++)
            {
                if (_sprites[i] == null)
                {
                    missingCount++;
                }
            }

            return missingCount == 0;
        }

        public static int GetSlotIndex(TokenColor color, SpecialType special)
        {
            return ((int)color * SpecialSlots) + (int)special;
        }
    }
}
