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
        }
        public void Beep() { fx.PlayOneShot(MakeTone(880f, 0.18f), 0.7f); }
        public void Win() { fx.PlayOneShot(MakeTone(660f, 0.15f), 0.8f); fx.PlayOneShot(MakeTone(990f, 0.3f), 0.8f); }

        static AudioClip MakeEngine()
        {
            int sr = 22050, n = sr / 2; // 0.5s loop
            var d = new float[n];
            float phase = 0, f = 55f;
            for (int i = 0; i < n; i++)
            {
                phase += f / sr;
                if (phase > 1) phase -= 1;
                float saw = phase * 2f - 1f;
                d[i] = saw * 0.5f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.25f;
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
