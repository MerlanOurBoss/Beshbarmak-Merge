using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Picks the next dish for the hand from relative weights.</summary>
    public static class SpawnPicker
    {
        /// <summary>While the kazan is almost full only this many of the smallest dishes are offered.</summary>
        public const int DangerLevels = 3;

        /// <param name="r01">Random value in [0, 1).</param>
        public static int Pick(int[] weights, float r01)
        {
            int sum = 0;
            foreach (int w in weights) sum += w;
            if (sum <= 0) return 0;
            float r = r01 * sum;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0) continue;
                r -= weights[i];
                if (r < 0f) return i;
            }
            for (int i = weights.Length - 1; i >= 0; i--)
                if (weights[i] > 0) return i;
            return 0;
        }

        /// <summary>
        /// Like <see cref="Pick(int[], float)"/>, but never deals the same dish three times in a row
        /// (<paramref name="last"/> and <paramref name="beforeLast"/> are the two dishes dealt before),
        /// and while <paramref name="danger"/> only small dishes come.
        /// </summary>
        public static int Pick(int[] weights, float r01, int last, int beforeLast, bool danger)
        {
            int n = danger ? Mathf.Min(DangerLevels, weights.Length) : weights.Length;
            var w = new int[n];
            for (int i = 0; i < n; i++) w[i] = weights[i];
            if (last == beforeLast && last >= 0 && last < n)
            {
                w[last] = 0;
                bool any = false;
                foreach (int x in w) any |= x > 0;
                if (!any) w[last] = weights[last];
            }
            return Pick(w, r01);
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
    /// One of each at the start, then more for points, alternating. Each next charge costs
    /// <see cref="StepGrowth"/> points more than the previous one: 500, 1600, 3300, 5600…
    /// </summary>
    public class HelperBank
    {
        public const int FirstStep = 500;
        public const int StepGrowth = 600;
        public const int StartCharges = 1;

        public int Spoons { get; private set; }
        public int Shakes { get; private set; }
        public int RewardsGiven => rewardsGiven;
        int rewardsGiven;

        public HelperBank() => Reset();

        public void Reset()
        {
            Spoons = StartCharges;
            Shakes = StartCharges;
            rewardsGiven = 0;
        }

        /// <summary>Continues a saved game.</summary>
        public void Restore(int spoons, int shakes, int given)
        {
            Spoons = spoons;
            Shakes = shakes;
            rewardsGiven = given;
        }

        /// <summary>Score needed for the k-th earned charge (k from 1).</summary>
        public static int Threshold(int k) => FirstStep * k + StepGrowth * k * (k - 1) / 2;

        /// <summary>Score at which the next charge will be given.</summary>
        public int NextThreshold => Threshold(rewardsGiven + 1);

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
            int given = 0;
            while (score >= Threshold(rewardsGiven + 1))
            {
                if (rewardsGiven % 2 == 0) Spoons++;
                else Shakes++;
                rewardsGiven++;
                given++;
            }
            return given;
        }
    }

    /// <summary>
    /// A guest (қонақ) who asks for a dish. Tapping the guest card serves a matching dish from the kazan:
    /// it leaves the kazan and pays <see cref="PointsPerScore"/>× its points. Guests are rare and never ask for more
    /// than <see cref="MaxOrderLevel"/>: the balance bot showed that frequent guests who also gave a helper made games
    /// endless, and that guests asking for big dishes ate more than half of what a beshbarmak is made of.
    /// </summary>
    [System.Serializable]
    public class GuestOrder
    {
        public const int FirstAfterDrops = 12;
        public const int GapDrops = 25;
        public const float Patience = 30f;
        public const int PointsPerScore = 4;
        public const int MaxOrderLevel = 5;

        public int level;
        public int need;
        public int served;
        public float timeLeft;

        public bool Done => served >= need;

        /// <summary>Asks for one of the dishes up to the biggest made so far (two of the small ones).</summary>
        public static GuestOrder Make(int maxLevel, System.Random r)
        {
            int hi = Mathf.Clamp(maxLevel, 2, MaxOrderLevel);
            int lo = Mathf.Max(1, hi - 2);
            int level = r.Next(lo, hi + 1);
            return new GuestOrder { level = level, need = level <= 3 ? 2 : 1, timeLeft = Patience };
        }

        public static int Reward(int dishScore) => dishScore * PointsPerScore;
    }

    /// <summary>Making one of the biggest dishes starts a feast: for a few seconds every point counts twice.</summary>
    public static class Feast
    {
        public const int FirstLevel = 8;
        public const int Multiplier = 2;

        /// <summary>Seconds of feast for making a dish of this level (0 if it doesn't start one).</summary>
        public static float Duration(int level) => level switch
        {
            < FirstLevel => 0f,
            FirstLevel => 8f,
            FirstLevel + 1 => 10f,
            _ => 14f,
        };
    }

    /// <summary>What happened during one game; used by achievements and the daily challenge.</summary>
    [System.Serializable]
    public class GameStats
    {
        public int score;
        public int maxLevel;
        public int maxCombo;
        public int merges;
        public int toys;
        public int helpersUsed;
        public int guestsServed;
        public int guestsCome;
        public int guestsLeft;
        public int feasts;
        public int[] made; // not readonly: JsonUtility skips readonly fields

        public GameStats(int dishCount) => made = new int[dishCount];
    }
}
