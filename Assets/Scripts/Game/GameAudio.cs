using UnityEngine;

namespace BlindDriver.Game
{
    // Procedural audio: engine hum (pitch by speed), crash thud, checkpoint beep.
    public class GameAudio
    {
        readonly AudioSource engine, fx;

        public GameAudio(GameObject host)
        {
            engine = host.AddComponent<AudioSource>();
            engine.clip = MakeEngine();
            engine.loop = true;
            engine.volume = 0.35f;
            engine.pitch = 0.8f;
            engine.Play();

            fx = host.AddComponent<AudioSource>();
        }

        public void SetSpeed(float speed, float vmax)
        {
            engine.pitch = 0.75f + 1.1f * Mathf.Clamp01(Mathf.Abs(speed) / vmax);
            engine.volume = 0.25f + 0.25f * Mathf.Clamp01(Mathf.Abs(speed) / vmax);
        }

        public void Crash(float hard)
        {
            fx.PlayOneShot(MakeNoise(0.35f, 0.2f), Mathf.Clamp01(hard / 40f) + 0.3f);
            fx.PlayOneShot(MakeTone(70f, 0.3f), 0.9f);
        }
        public void Beep() { fx.PlayOneShot(MakeTone(660f, 0.14f), 0.6f); fx.PlayOneShot(MakeTone(880f, 0.22f), 0.6f); }
        public void Win() { fx.PlayOneShot(MakeTone(523f, 0.25f), 0.8f); fx.PlayOneShot(MakeTone(659f, 0.35f), 0.8f); fx.PlayOneShot(MakeTone(784f, 0.5f), 0.8f); }

        static AudioClip MakeEngine()
        {
            int sr = 22050, n = sr / 2; // 0.5s loop, 60 Hz = 30 whole cycles so it loops without a click
            var d = new float[n];
            var rng = new System.Random(3);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float v = Mathf.Sin(2 * Mathf.PI * 60f * t) * 0.5f
                        + Mathf.Sin(2 * Mathf.PI * 120f * t) * 0.3f * (0.7f + 0.3f * Mathf.Sin(2 * Mathf.PI * 4f * t))
                        + Mathf.Sin(2 * Mathf.PI * 180f * t) * 0.15f
                        + Mathf.Sin(2 * Mathf.PI * 240f * t) * 0.08f;
                float nz = (float)(rng.NextDouble() * 2 - 1) * 0.05f;
                lp += (nz - lp) * 0.2f;
                d[i] = (v + lp) * 0.7f;
            }
            var c = AudioClip.Create("engine", n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip MakeNoise(float dur, float decay)
        {
            int sr = 22050, n = (int)(sr * dur);
            var d = new float[n];
            var rng = new System.Random(7);
            for (int i = 0; i < n; i++)
                d[i] = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-i / (float)n / decay);
            var c = AudioClip.Create("noise" + dur, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip MakeTone(float freq, float dur)
        {
            int sr = 22050, n = (int)(sr * dur);
            var d = new float[n];
            for (int i = 0; i < n; i++)
                d[i] = Mathf.Sin(2 * Mathf.PI * freq * i / sr) * Mathf.Exp(-3f * i / (float)n);
            var c = AudioClip.Create("tone" + freq, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
