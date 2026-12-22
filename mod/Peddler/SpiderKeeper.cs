using UnityEngine;

namespace TheLongingDecrypted.Peddler
{
    /// <summary>
    /// How the spider behind the counter holds itself right now. The stall and the shop card show the same spider, so
    /// both read their picture from here.
    /// </summary>
    internal static class SpiderKeeper
    {
        public const int Idle = 0, Blink = 1, Wave = 2, Hop = 3;

        public static readonly string[] Small =
        {
            "shop/spider_idle.png", "shop/spider_blink.png", "shop/spider_wave.png", "shop/spider_hop.png",
        };

        public static readonly string[] Large =
        {
            "shop/portrait_idle.png", "shop/portrait_blink.png", "shop/portrait_wave.png", "shop/portrait_hop.png",
        };

        private const float HopSeconds = 0.34f;
        private const float BlinkSeconds = 0.14f;

        private static float _hopAt = -10f;
        private static int _hops;
        private static float _waveUntil;
        private static float _blinkAt;

        public static void Jump(int times)
        {
            _hopAt = Time.unscaledTime;
            _hops = times;
        }

        public static void Greet(float seconds)
        {
            _waveUntil = Time.unscaledTime + seconds;
        }

        private static bool Hopping => Time.unscaledTime - _hopAt < HopSeconds * _hops;

        /// <summary>Which picture to show this frame.</summary>
        public static int Pose
        {
            get
            {
                float now = Time.unscaledTime;
                if (Hopping)
                {
                    return Hop;
                }
                if (now < _waveUntil)
                {
                    // Taps the air with its raised legs.
                    return Mathf.Repeat(_waveUntil - now, 0.5f) < 0.32f ? Wave : Idle;
                }
                if (now > _blinkAt + BlinkSeconds)
                {
                    _blinkAt = now + Random.Range(2.2f, 6.5f);
                }
                return now >= _blinkAt ? Blink : Idle;
            }
        }

        /// <summary>Height above the counter, from 0 to 1.</summary>
        public static float Lift => Hopping ? Mathf.Abs(Mathf.Sin((Time.unscaledTime - _hopAt) / HopSeconds * Mathf.PI)) : 0f;

        /// <summary>Slow breathing, as a change in height.</summary>
        public static float Breath => Hopping ? 0f : Mathf.Sin(Time.unscaledTime * 1.6f) * 0.012f;
    }
}
