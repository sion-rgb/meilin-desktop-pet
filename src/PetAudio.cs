using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Reflection;
using System.Security;

namespace BerryPet
{
    internal sealed class PetAudio : IDisposable
    {
        private readonly Dictionary<string, List<byte[]>> voices = new Dictionary<string, List<byte[]>>();
        private readonly Dictionary<string, byte[]> effects = new Dictionary<string, byte[]>();
        private readonly Dictionary<string, int> previous = new Dictionary<string, int>();
        private readonly Random random = new Random();
        private readonly string settingsPath;
        private SoundPlayer player;
        private MemoryStream playingStream;

        internal bool VoiceEnabled { get; private set; }
        internal bool EffectsEnabled { get; private set; }
        internal bool AutomaticSpeech { get; private set; }
        internal int Volume { get; private set; }

        internal PetAudio()
        {
            VoiceEnabled = true;
            EffectsEnabled = true;
            AutomaticSpeech = true;
            Volume = 65;
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!String.IsNullOrEmpty(localAppData))
                settingsPath = Path.Combine(localAppData, "MeilinDesktopPet", "audio-settings.txt");
            LoadSettings();

            Assembly assembly = Assembly.GetExecutingAssembly();
            string[] names = assembly.GetManifestResourceNames();
            Array.Sort(names, StringComparer.Ordinal);
            foreach (string name in names)
            {
                if (!name.StartsWith("audio.", StringComparison.Ordinal) ||
                    !name.EndsWith(".wav", StringComparison.Ordinal)) continue;
                using (Stream source = assembly.GetManifestResourceStream(name))
                using (var copy = new MemoryStream())
                {
                    source.CopyTo(copy);
                    byte[] data = copy.ToArray();
                    if (data.Length < 44) continue;
                    if (name.StartsWith("audio.voice-", StringComparison.Ordinal))
                    {
                        string key = name.Substring("audio.voice-".Length);
                        int suffix = key.LastIndexOf('-');
                        if (suffix <= 0) continue;
                        key = key.Substring(0, suffix);
                        if (!voices.ContainsKey(key)) voices.Add(key, new List<byte[]>());
                        voices[key].Add(data);
                    }
                    else if (name.StartsWith("audio.sfx-", StringComparison.Ordinal))
                    {
                        string key = name.Substring("audio.sfx-".Length);
                        effects[key.Substring(0, key.Length - 4)] = data;
                    }
                }
            }
        }

        internal void ToggleVoice() { VoiceEnabled = !VoiceEnabled; Stop(); SaveSettings(); }
        internal void ToggleEffects() { EffectsEnabled = !EffectsEnabled; Stop(); SaveSettings(); }
        internal void ToggleAutomaticSpeech() { AutomaticSpeech = !AutomaticSpeech; SaveSettings(); }
        internal void SetVolume(int value) { Volume = value; Stop(); SaveSettings(); }

        internal void React(string eventName, bool automatic)
        {
            if (automatic && (!AutomaticSpeech || !VoiceEnabled)) return;
            byte[] voice = null;
            List<byte[]> choices;
            if (VoiceEnabled && voices.TryGetValue(eventName, out choices) && choices.Count > 0)
            {
                int last;
                int index = random.Next(choices.Count);
                if (choices.Count > 1 && previous.TryGetValue(eventName, out last) && index == last)
                    index = (index + 1 + random.Next(choices.Count - 1)) % choices.Count;
                previous[eventName] = index;
                voice = choices[index];
            }
            byte[] effect = null;
            if (EffectsEnabled) effects.TryGetValue(eventName, out effect);
            if (voice == null && effect == null) return;

            Stop();
            try
            {
                playingStream = new MemoryStream(Mix(voice, effect, Volume), false);
                player = new SoundPlayer(playingStream);
                player.Load();
                player.Play();
            }
            catch (InvalidOperationException) { Stop(); }
            catch (IOException) { Stop(); }
            catch (System.ComponentModel.Win32Exception) { Stop(); }
        }

        private static byte[] Mix(byte[] voice, byte[] effect, int volume)
        {
            byte[] header = voice ?? effect;
            int voiceLength = voice == null ? 0 : voice.Length - 44;
            int effectLength = effect == null ? 0 : effect.Length - 44;
            int length = Math.Max(voiceLength, effectLength);
            var result = new byte[44 + length];
            Buffer.BlockCopy(header, 0, result, 0, 44);
            Buffer.BlockCopy(BitConverter.GetBytes(36 + length), 0, result, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(length), 0, result, 40, 4);
            for (int i = 0; i < length; i += 2)
            {
                int sample = 0;
                if (i < voiceLength) sample += BitConverter.ToInt16(voice, 44 + i);
                if (i < effectLength) sample += BitConverter.ToInt16(effect, 44 + i);
                sample = Math.Max(Int16.MinValue, Math.Min(Int16.MaxValue, sample * volume / 100));
                result[44 + i] = (byte)sample;
                result[45 + i] = (byte)(sample >> 8);
            }
            return result;
        }

        private void Stop()
        {
            if (player != null)
            {
                player.Stop();
                player.Dispose();
                player = null;
            }
            if (playingStream != null)
            {
                playingStream.Dispose();
                playingStream = null;
            }
        }

        private void LoadSettings()
        {
            if (settingsPath == null) return;
            try
            {
                if (!File.Exists(settingsPath)) return;
                foreach (string line in File.ReadAllLines(settingsPath))
                {
                    string[] parts = line.Split(new[] { '=' }, 2);
                    if (parts.Length != 2) continue;
                    bool flag;
                    int number;
                    if (parts[0] == "voice" && Boolean.TryParse(parts[1], out flag)) VoiceEnabled = flag;
                    else if (parts[0] == "effects" && Boolean.TryParse(parts[1], out flag)) EffectsEnabled = flag;
                    else if (parts[0] == "automatic" && Boolean.TryParse(parts[1], out flag)) AutomaticSpeech = flag;
                    else if (parts[0] == "volume" && Int32.TryParse(parts[1], out number) &&
                             (number == 35 || number == 65 || number == 100)) Volume = number;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
        }

        private void SaveSettings()
        {
            if (settingsPath == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
                string pending = settingsPath + ".tmp";
                File.WriteAllLines(pending, new[] {
                    "voice=" + VoiceEnabled, "effects=" + EffectsEnabled,
                    "automatic=" + AutomaticSpeech, "volume=" + Volume });
                if (File.Exists(settingsPath)) File.Replace(pending, settingsPath, null);
                else File.Move(pending, settingsPath);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
        }

        public void Dispose() { Stop(); }
    }
}
