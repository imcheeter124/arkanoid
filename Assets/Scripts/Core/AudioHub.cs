using UnityEngine;

namespace BrickGame.Core
{
    public enum Sfx { Paddle, Brick, BrickStrong, Wall, Bonus, LifeLost, Win, Lose, Click, Launch, Laser, Enemy, Explode, LifeUp }

    /// <summary>Звук гри. Усі ефекти та фонова мелодія синтезуються в коді.</summary>
    public class AudioHub : MonoBehaviour
    {
        const int Rate = 44100;
        AudioSource _sfx, _music;
        AudioClip[] _clips;
        float _musicVolume = 0.5f, _sfxVolume = 0.8f;

        void Awake()
        {
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _music = gameObject.AddComponent<AudioSource>();
            _music.loop = true;
            _music.playOnAwake = false;

            _clips = new AudioClip[System.Enum.GetValues(typeof(Sfx)).Length];
            _clips[(int)Sfx.Paddle] = Tone("paddle", 0.08f, 330f, 420f, 0.5f);
            _clips[(int)Sfx.Brick] = Tone("brick", 0.09f, 660f, 880f, 0.45f);
            _clips[(int)Sfx.BrickStrong] = Tone("strong", 0.07f, 240f, 200f, 0.5f);
            _clips[(int)Sfx.Wall] = Tone("wall", 0.05f, 200f, 180f, 0.3f);
            _clips[(int)Sfx.Bonus] = Tone("bonus", 0.25f, 520f, 1040f, 0.45f);
            _clips[(int)Sfx.LifeLost] = Tone("lost", 0.45f, 300f, 90f, 0.55f);
            _clips[(int)Sfx.Win] = Tone("win", 0.7f, 440f, 1320f, 0.5f);
            _clips[(int)Sfx.Lose] = Tone("lose", 0.8f, 220f, 60f, 0.55f);
            _clips[(int)Sfx.Click] = Tone("click", 0.04f, 900f, 700f, 0.3f);
            _clips[(int)Sfx.Launch] = Tone("launch", 0.12f, 400f, 700f, 0.4f);
            _clips[(int)Sfx.Laser] = Tone("laser", 0.1f, 1400f, 500f, 0.25f);
            _clips[(int)Sfx.Enemy] = Tone("enemy", 0.18f, 900f, 300f, 0.4f);
            _clips[(int)Sfx.Explode] = Tone("explode", 0.6f, 180f, 40f, 0.6f);
            _clips[(int)Sfx.LifeUp] = Tone("lifeup", 0.5f, 660f, 1760f, 0.4f);

            _music.clip = Melody();
            _music.Play();
        }

        public void Apply(Data.GameConfig c)
        {
            AudioListener.volume = c.masterVolume;
            _musicVolume = c.musicVolume;
            _sfxVolume = c.sfxVolume;
            _music.volume = _musicVolume * 0.35f;
        }

        public void Play(Sfx sfx) => _sfx.PlayOneShot(_clips[(int)sfx], _sfxVolume);

        /// <summary>Короткий тон зі зміною висоти та згасанням: трохи нижчий і «глухіший» (згладжений шумом
        /// та простим низькочастотним фільтром), як звук старого динаміка.</summary>
        static AudioClip Tone(string name, float seconds, float f0, float f1, float gain)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float phase = 0f, lp = 0f;
            var rnd = new System.Random(name.GetHashCode());
            f0 *= 0.8f;
            f1 *= 0.8f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t) / Rate;
                float env = Mathf.Min(1f, t * 40f) * (1f - t) * (1f - t);
                float s = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2f) * 0.25f + ((float)rnd.NextDouble() - 0.5f) * 0.1f;
                lp += (s - lp) * 0.35f; // низькочастотний фільтр: прибирає «дзвінкість»
                data[i] = lp * env * gain * 1.2f;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------- фонова музика: 8-бітний чиптюн ----------
        // Синтез як у звукових чипах старих консолей: два прямокутні («пульсові») канали — мелодія та
        // швидке арпеджіо акордів, трикутний канал — бас, шумовий канал — ударні. Тональність ля мінор,
        // акорди Am – F – G – E (по два такти), темп ~136 BPM, цикл ≈ 14 с без шву.

        const float StepSec = 0.11f;      // одна шістнадцята
        const int StepsPerBlock = 32;     // два такти на акорд

        // мелодія вісімками: нота, '-' — тягнути попередню, '.' — пауза
        static readonly string[] Lead =
        {
            "A4 C5 E5 A5 G5 E5 C5 D5 E5 - C5 A4 - - . .",
            "F4 A4 C5 F5 E5 C5 A4 C5 D5 - C5 A4 - - . .",
            "G4 B4 D5 G5 F5 D5 B4 D5 E5 - D5 B4 - - . .",
            "E4 G#4 B4 E5 D5 B4 G#4 B4 A4 - - - G#4 - . .",
        };

        // акорди (MIDI-номери нот) для арпеджіо та баса
        static readonly int[][] Chords =
        {
            new[] { 57, 60, 64 }, // Am
            new[] { 53, 57, 60 }, // F
            new[] { 55, 59, 62 }, // G
            new[] { 52, 56, 59 }, // E
        };

        static AudioClip Melody()
        {
            int stepSamples = Mathf.RoundToInt(StepSec * Rate);
            int totalSteps = Chords.Length * StepsPerBlock;
            var data = new float[totalSteps * stepSamples];

            for (int block = 0; block < Chords.Length; block++)
            {
                int start = block * StepsPerBlock;
                var chord = Chords[block];

                // мелодія: пульс 25 %
                var tokens = Lead[block].Split(' ');
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (tokens[i] == "-" || tokens[i] == ".") continue;
                    int len = 1;
                    while (i + len < tokens.Length && tokens[i + len] == "-") len++;
                    Note(data, (start + i * 2) * stepSamples, len * 2 * stepSamples, Midi(tokens[i]), 0.25f, 0.085f, Wave.Pulse);
                }

                // арпеджіо шістнадцятками на октаву вище: пульс 12,5 % (тонкий «дзвінкий» тембр)
                for (int s = 0; s < StepsPerBlock; s++)
                    Note(data, (start + s) * stepSamples, stepSamples, chord[s % 3] + 12, 0.125f, 0.03f, Wave.Pulse);

                // бас вісімками: тоніка з октавними стрибками, трикутна хвиля
                for (int s = 0; s < StepsPerBlock; s += 2)
                    Note(data, (start + s) * stepSamples, 2 * stepSamples, chord[0] - 12 + (s % 4 == 2 ? 12 : 0), 0f, 0.16f, Wave.Triangle);

                // ударні: «бочка» на сильні долі, «малий» на 2 і 4, «хет» на кожну вісімку
                for (int s = 0; s < StepsPerBlock; s++)
                {
                    int at = (start + s) * stepSamples;
                    if (s % 8 == 0) Kick(data, at);
                    if (s % 8 == 4) Noise(data, at, 0.12f, 0.07f, 30f);
                    if (s % 2 == 0) Noise(data, at, 0.025f, 0.025f, 120f);
                }
            }

            // легке «зниження розрядності» — характерна шорсткість старих звукових чипів
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Round(data[i] * 96f) / 96f;

            var clip = AudioClip.Create("music", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        enum Wave { Pulse, Triangle }

        /// <summary>Одна нота: прямокутна хвиля з заданою шпаруватістю або трикутна; коротка атака,
        /// невеликий спад до рівня витримки й затухання в кінці (щоб ноти не «клацали»).</summary>
        static void Note(float[] data, int start, int length, int midi, float duty, float gain, Wave wave)
        {
            float freq = 440f * Mathf.Pow(2f, (midi - 69) / 12f);
            float phase = 0f;
            int release = Mathf.Min(length / 3, Rate / 100);
            for (int i = 0; i < length && start + i < data.Length; i++)
            {
                phase += freq / Rate;
                float p = phase - Mathf.Floor(phase);
                float pulse = p < duty ? 1f : -1f;
                float v = wave == Wave.Pulse ? pulse : 1f - 4f * Mathf.Abs(p - 0.5f);
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t * 400f) * Mathf.Lerp(0.65f, 1f, Mathf.Exp(-t * 12f));
                if (i > length - release) env *= (length - i) / (float)release;
                data[start + i] += v * env * gain;
            }
        }

        static readonly System.Random NoiseRnd = new System.Random(8);

        /// <summary>Шумовий удар (малий барабан або хай-хет): «білий» шум, що швидко згасає.</summary>
        static void Noise(float[] data, int start, float seconds, float gain, float decay)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            float hold = 0f;
            for (int i = 0; i < n && start + i < data.Length; i++)
            {
                // як у NES: нове значення шуму не на кожен семпл, а через кілька — «зернистіший» звук
                if (i % 4 == 0) hold = (float)NoiseRnd.NextDouble() * 2f - 1f;
                data[start + i] += hold * Mathf.Exp(-i / (float)Rate * decay) * gain;
            }
        }

        /// <summary>«Бочка»: трикутна хвиля, що швидко падає за висотою.</summary>
        static void Kick(float[] data, int start)
        {
            int n = Mathf.CeilToInt(0.12f * Rate);
            float phase = 0f;
            for (int i = 0; i < n && start + i < data.Length; i++)
            {
                float t = i / (float)Rate;
                phase += Mathf.Lerp(150f, 45f, Mathf.Min(1f, t * 12f)) / Rate;
                float p = phase - Mathf.Floor(phase);
                data[start + i] += (1f - 4f * Mathf.Abs(p - 0.5f)) * Mathf.Exp(-t * 25f) * 0.2f;
            }
        }

        static int Midi(string note)
        {
            // «A4», «C5», «G#4» → номер MIDI-ноти
            int[] semis = { 9, 11, 0, 2, 4, 5, 7 }; // A B C D E F G
            int n = semis[note[0] - 'A'];
            int idx = 1;
            if (note[idx] == '#') { n++; idx++; }
            int octave = note[idx] - '0';
            return (octave + 1) * 12 + n;
        }
    }
}
