using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Picks the next dish for the hand from relative weights.</summary>
    public static class SpawnPicker
    {
        /// <param name="r01">Random value in [0, 1).</param>
        public static int Pick(int[] weights, float r01)
        {
            int sum = 0;
            foreach (int w in weights) sum += w;
            float r = r01 * sum;
            for (int i = 0; i < weights.Length; i++)
            {
                r -= weights[i];
                if (r < 0f) return i;
            }
            return 0;
        }
    }

    /// <summary>
    /// Merges that follow each other within <see cref="Window"/> seconds form a combo.
    /// The n-th merge of a combo is worth ×n points (up to ×<see cref="MaxMultiplier"/>).
    /// </summary>
    public class ComboTracker
    {
        public const float Window = 1.5f;
        public const int MaxMultiplier = 5;

        public int Count { get; private set; }
        public int Best { get; private set; }
        float lastTime = float.NegativeInfinity;

        public int Multiplier => Mathf.Clamp(Count, 1, MaxMultiplier);

        /// <summary>Registers a merge at <paramref name="time"/> and returns the new combo length.</summary>
        public int Register(float time)
        {
            Count = time - lastTime <= Window ? Count + 1 : 1;
            lastTime = time;
            if (Count > Best) Best = Count;
            return Count;
        }

        /// <summary>True while the last merge is recent enough for the next one to continue the combo.</summary>
        public bool IsActive(float time) => Count > 1 && time - lastTime <= Window;

        public void Reset()
        {
            Count = 0;
            Best = 0;
            lastTime = float.NegativeInfinity;
        }

        public static int Apply(int points, int combo) => points * Mathf.Clamp(combo, 1, MaxMultiplier);
    }

    public enum Helper { Spoon, Shake }

    /// <summary>
    /// Charges of the two helpers: the spoon (қасық) removes one dish, shaking stirs the kazan.
    /// One of each at the start, then one more every <see cref="RewardStep"/> points, alternating.
    /// </summary>
    public class HelperBank
    {
        public const int RewardStep = 300;
        public const int StartCharges = 1;

        public int Spoons { get; private set; }
        public int Shakes { get; private set; }
        int rewardsGiven;

        public HelperBank() => Reset();

        public void Reset()
        {
            Spoons = StartCharges;
            Shakes = StartCharges;
            rewardsGiven = 0;
        }

        public int Count(Helper h) => h == Helper.Spoon ? Spoons : Shakes;

        public bool TryUse(Helper h)
        {
            if (Count(h) <= 0) return false;
            if (h == Helper.Spoon) Spoons--;
            else Shakes--;
            return true;
        }

        /// <summary>Gives the charges earned by reaching <paramref name="score"/>; returns how many were given.</summary>
        public int OnScore(int score)
        {
            int earned = score / RewardStep;
            int given = 0;
            while (rewardsGiven < earned)
            {
                if (rewardsGiven % 2 == 0) Spoons++;
                else Shakes++;
                rewardsGiven++;
                given++;
            }
            return given;
        }
    }

    /// <summary>What happened during one game; used by achievements and the daily challenge.</summary>
    public class GameStats
    {
        public int score;
        public int maxLevel;
        public int maxCombo;
        public int merges;
        public int toys;
        public int helpersUsed;
        public readonly int[] made;

        public GameStats(int dishCount) => made = new int[dishCount];
    }
}
