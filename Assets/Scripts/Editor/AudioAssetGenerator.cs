using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SortIt.Editor
{
    /// <summary>
    /// Procedurally synthesizes crisp, royalty-free 16-bit WAV sound effects and ambient loop music
    /// for Sort It! - Liquid Puzzle, removing any need for third-party audio downloads.
    /// </summary>
    public static class AudioAssetGenerator
    {
        private const int SampleRate = 44100;

        [MenuItem("Sort It/Assets/Generate Procedural Audio")]
        public static void GenerateAll()
        {
            Directory.CreateDirectory("Assets/Audio/SFX");
            Directory.CreateDirectory("Assets/Audio/Music");

            WriteGlassTap("Assets/Audio/SFX/sfx_tube_select.wav", 880f, 1320f, 0.14f);
            WriteGlassTap("Assets/Audio/SFX/sfx_tube_deselect.wav", 660f, 480f, 0.12f);
            WritePourStart("Assets/Audio/SFX/sfx_pour_start.wav", 0.18f);
            WriteLiquidFlowLoop("Assets/Audio/SFX/sfx_liquid_flow.wav", 2.0f);
            WriteLiquidSplash("Assets/Audio/SFX/sfx_liquid_splash.wav", 0.24f);
            WriteInvalidMove("Assets/Audio/SFX/sfx_invalid_move.wav", 0.22f);
            WriteArpeggio("Assets/Audio/SFX/sfx_undo.wav", new[] { 659.25f, 523.25f }, 0.20f, 0.055f);
            WriteRestartSweep("Assets/Audio/SFX/sfx_restart.wav", 0.30f);
            WriteArpeggio("Assets/Audio/SFX/sfx_add_tube.wav", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.38f, 0.055f);
            WriteButtonClick("Assets/Audio/SFX/sfx_button_click.wav", 0.075f);
            WriteArpeggio("Assets/Audio/SFX/sfx_tube_complete.wav", new[] { 783.99f, 987.77f, 1174.66f, 1567.98f }, 0.48f, 0.06f);
            WriteArpeggio("Assets/Audio/SFX/sfx_level_complete.wav", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1567.98f }, 0.95f, 0.085f);
            WriteAmbientMusicLoop("Assets/Audio/Music/AmbientPuzzleLoop.wav", 16.0f);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureAudioImporter("Assets/Audio/Music/AmbientPuzzleLoop.wav", isMusic: true);
            string[] sfxFiles = Directory.GetFiles("Assets/Audio/SFX", "*.wav");
            foreach (string path in sfxFiles)
            {
                ConfigureAudioImporter(path.Replace('\\', '/'), isMusic: false);
            }

            Debug.Log("[AudioAssetGenerator] Generated all procedural WAV assets in Assets/Audio/.");
        }

        private static void ConfigureAudioImporter(string assetPath, bool isMusic)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) return;

            importer.forceToMono = !isMusic;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = isMusic ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = isMusic ? 0.55f : 0.75f;
            importer.defaultSampleSettings = settings;
            var serializedImporter = new SerializedObject(importer);
            SerializedProperty preloadProp = serializedImporter.FindProperty("m_DefaultSettings.preloadAudioData");
            if (preloadProp != null)
            {
                preloadProp.boolValue = !isMusic;
                serializedImporter.ApplyModifiedPropertiesWithoutUndo();
            }
            importer.SaveAndReimport();
        }

        private static void WriteGlassTap(string path, float fStart, float fEnd, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            double phase1 = 0, phase2 = 0;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(fStart, fEnd, u);
                phase1 += freq / SampleRate;
                phase2 += (freq * 2.41f) / SampleRate;

                float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 24f);
                float sample = (Mathf.Sin((float)(phase1 * Math.PI * 2)) * 0.7f
                             + Mathf.Sin((float)(phase2 * Math.PI * 2)) * 0.25f) * env * 0.55f;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            WriteWavMono(path, data);
        }

        private static void WritePourStart(string path, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            double phase = 0;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(320f, 640f, u * u);
                phase += freq / SampleRate;

                float env = Mathf.Sin(u * Mathf.PI);
                float sample = Mathf.Sin((float)(phase * Math.PI * 2)) * env * 0.42f;
                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            WriteWavMono(path, data);
        }

        private static void WriteLiquidFlowLoop(string path, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            var rng = new System.Random(404);
            float lp1 = 0f, lp2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += 0.14f * (white - lp1);
                lp2 += 0.04f * (white - lp2);
                float band = lp1 - lp2;

                // Harmonic bubble glugs at exact integer loop cycles so loop seam is zero-click
                float mod = 0.65f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f * 4f);
                float glugFreq = 420f + 160f * Mathf.Sin(t * Mathf.PI * 2f * 6f);
                float glug = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Round(glugFreq / 2f) * 2f) * 0.12f * (0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 9f));
                data[i] = Mathf.Clamp((band * 1.35f * mod + glug) * 0.45f, -1f, 1f);
            }

            // Smooth crossfade first/last 25ms for guaranteed clickless looping
            int fadeSamples = Mathf.Min(1100, count / 8);
            for (int i = 0; i < fadeSamples; i++)
            {
                float w = (float)i / fadeSamples;
                float mixed = data[i] * w + data[count - fadeSamples + i] * (1f - w);
                data[i] = mixed;
                data[count - fadeSamples + i] = mixed;
            }
            WriteWavMono(path, data);
        }

        private static void WriteLiquidSplash(string path, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            double phase = 0;
            var rng = new System.Random(808);
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(260f, 920f, Mathf.Sqrt(u));
                phase += freq / SampleRate;
                float bloop = Mathf.Sin((float)(phase * Math.PI * 2)) * Mathf.Exp(-t * 18f);

                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.25f * (noise - lp);
                float spray = lp * Mathf.Exp(-t * 28f) * 0.45f;

                data[i] = Mathf.Clamp((bloop * 0.65f + spray) * 0.65f, -1f, 1f);
            }
            WriteWavMono(path, data);
        }

        private static void WriteInvalidMove(string path, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float pulse1 = Mathf.Exp(-Mathf.Pow((t - 0.025f) / 0.022f, 2f));
                float pulse2 = Mathf.Exp(-Mathf.Pow((t - 0.115f) / 0.028f, 2f));
                float wave = Mathf.Sin(t * 2f * Mathf.PI * 195f) * pulse1 + Mathf.Sin(t * 2f * Mathf.PI * 155f) * pulse2;
                data[i] = Mathf.Clamp(wave * 0.45f, -1f, 1f);
            }
            WriteWavMono(path, data);
        }

        private static void WriteRestartSweep(string path, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float u = t / duration;
                float freq = Mathf.Lerp(780f, 360f, u);
                phase += freq / SampleRate;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 1.4f);
                data[i] = Mathf.Clamp(Mathf.Sin((float)(phase * Math.PI * 2)) * env * 0.45f, -1f, 1f);
            }
            WriteWavMono(path, data);
        }

        private static void WriteButtonClick(string path, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t / 0.002f) * Mathf.Exp(-t * 58f);
                float sig = Mathf.Sin(2f * Mathf.PI * 1180f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.3f;
                data[i] = Mathf.Clamp(sig * env * 0.48f, -1f, 1f);
            }
            WriteWavMono(path, data);
        }

        private static void WriteArpeggio(string path, float[] freqs, float duration, float stepSeconds)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];

            for (int n = 0; n < freqs.Length; n++)
            {
                int startSample = Mathf.FloorToInt(n * stepSeconds * SampleRate);
                float freq = freqs[n];
                for (int i = startSample; i < count; i++)
                {
                    float dt = (float)(i - startSample) / SampleRate;
                    float env = Mathf.Min(1f, dt / 0.005f) * Mathf.Exp(-dt * 9.5f);
                    float tone = Mathf.Sin(2f * Mathf.PI * freq * dt) * 0.72f + Mathf.Sin(2f * Mathf.PI * freq * 2f * dt) * 0.18f;
                    data[i] += tone * env * 0.28f;
                }
            }

            for (int i = 0; i < count; i++)
                data[i] = Mathf.Clamp(data[i], -0.98f, 0.98f);

            WriteWavMono(path, data);
        }

        private static void WriteAmbientMusicLoop(string path, float duration)
        {
            int count = Mathf.CeilToInt(duration * SampleRate);
            float[] data = new float[count];

            // Calm 4-bar marimba & pad progression: Cmaj7 - Am7 - Fmaj7 - G6 (4s per bar)
            float[][] chords =
            {
                new[] { 261.63f, 329.63f, 392.00f, 493.88f },
                new[] { 220.00f, 261.63f, 329.63f, 392.00f },
                new[] { 174.61f, 261.63f, 349.23f, 440.00f },
                new[] { 196.00f, 293.66f, 392.00f, 493.88f }
            };

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                int bar = Mathf.Clamp(Mathf.FloorToInt(t / 4f), 0, 3);
                float barTime = t - bar * 4f;
                float barEnv = Mathf.Min(1f, barTime / 0.45f) * Mathf.Min(1f, (4f - barTime) / 0.45f);

                float sum = 0f;
                float[] ch = chords[bar];
                for (int c = 0; c < ch.Length; c++)
                    sum += Mathf.Sin(2f * Mathf.PI * ch[c] * 0.5f * t) * 0.14f;

                // Soft rhythmic bell pulse on beats every 1.0s
                float beatTime = t % 1.0f;
                int noteIdx = Mathf.FloorToInt(t) % 4;
                float bellFreq = ch[noteIdx] * 2f;
                float bellEnv = Mathf.Min(1f, beatTime / 0.01f) * Mathf.Exp(-beatTime * 4.5f);
                float bell = Mathf.Sin(2f * Mathf.PI * bellFreq * beatTime) * bellEnv * 0.18f;

                data[i] = Mathf.Clamp((sum * barEnv + bell) * 0.55f, -0.95f, 0.95f);
            }

            // Seam crossfade over 0.25s for clean endless loop
            int fade = Mathf.FloorToInt(0.25f * SampleRate);
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                float seam = data[i] * w + data[count - fade + i] * (1f - w);
                data[i] = seam;
                data[count - fade + i] = seam;
            }

            WriteWavMono(path, data);
        }

        private static void WriteWavMono(string path, float[] samples)
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream))
            {
                int byteRate = SampleRate * 2;
                int dataBytes = samples.Length * 2;

                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataBytes);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // Mono
                writer.Write(SampleRate);
                writer.Write(byteRate);
                writer.Write((short)2); // BlockAlign
                writer.Write((short)16); // BitsPerSample
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(dataBytes);

                for (int i = 0; i < samples.Length; i++)
                {
                    short val = (short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                    writer.Write(val);
                }
            }
        }
    }
}
