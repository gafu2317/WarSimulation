using System.Collections.Generic;
using UnityEngine;

public enum UiSoundKind
{
    Click,
    Confirm,
    Cancel,
    Tab,
    Step,
    Equip,
    Alert,
    Victory,
    Defeat,
}

public static class UiSoundPlayer
{
    private const int SampleRate = 44100;

    private static AudioSource s_source;
    private static readonly Dictionary<UiSoundKind, AudioClip> s_clips = new();
    private static float s_lastStepAt = -1f;
    private static bool s_quitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_source = null;
        s_clips.Clear();
        s_lastStepAt = -1f;
        s_quitting = false;
    }

    public static void Play(UiSoundKind kind)
    {
        if (!Application.isPlaying || s_quitting) return;

        if (kind == UiSoundKind.Step)
        {
            float now = Time.unscaledTime;
            if (now - s_lastStepAt < 0.045f) return;
            s_lastStepAt = now;
        }

        AudioSource source = EnsureSource();
        if (source == null) return;

        AudioClip clip = GetClip(kind);
        if (clip == null) return;

        float seVolume = CombatAudioPlayer.Existing != null && CombatAudioPlayer.Existing.Settings != null
            ? CombatAudioPlayer.Existing.Settings.SeVolume
            : 0.8f;
        float gain = kind == UiSoundKind.Step ? 0.45f : kind == UiSoundKind.Click ? 0.65f : 0.85f;
        source.PlayOneShot(clip, Mathf.Clamp01(seVolume * gain));
    }

    public static UiSoundKind InferFromButton(string objectName, string labelText)
    {
        string text = (labelText ?? string.Empty) + " " + (objectName ?? string.Empty);
        if (text.Contains("戻る") || text.Contains("閉じる") || text.Contains("キャンセル") ||
            text.Contains("外す") || text.Contains("Cancel") || text.Contains("Close") || text.Contains("Back"))
        {
            return UiSoundKind.Cancel;
        }

        if (text.Contains("撤退"))
        {
            return UiSoundKind.Alert;
        }

        if (text.Contains("決定") || text.Contains("確定") || text.Contains("出発") || text.Contains("計画") ||
            text.Contains("予約") || text.Contains("登録") || text.Contains("発動") || text.Contains("開始") ||
            text.Contains("防衛") || text.Contains("Confirm") || text.Contains("Start") || text.Contains("Cast"))
        {
            return UiSoundKind.Confirm;
        }

        if (text.Contains("装備") || text.Contains("入れ替え") || text.Contains("Equip"))
        {
            return UiSoundKind.Equip;
        }

        if (text.Contains("タブ") || text.Contains("Tab") || text.Contains("学校") || text.Contains("教会"))
        {
            return UiSoundKind.Tab;
        }

        return UiSoundKind.Click;
    }

    private static AudioSource EnsureSource()
    {
        if (s_source != null) return s_source;
        if (Object.FindAnyObjectByType<AudioListener>() == null) return null;

        var host = new GameObject("UiSoundHost")
        {
            hideFlags = HideFlags.HideAndDontSave,
        };
        Object.DontDestroyOnLoad(host);
        var listenerHelper = host.AddComponent<UiSoundLifetime>();
        listenerHelper.OnQuit += () => s_quitting = true;
        s_source = host.AddComponent<AudioSource>();
        s_source.playOnAwake = false;
        s_source.spatialBlend = 0f;
        return s_source;
    }

    private static AudioClip GetClip(UiSoundKind kind)
    {
        if (s_clips.TryGetValue(kind, out AudioClip cached) && cached != null) return cached;

        AudioClip clip = kind switch
        {
            UiSoundKind.Click => BuildTone("UiClick", 0.048f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 75f);
                return (Mathf.Sin(t * 920f * Mathf.PI * 2f) + 0.35f * Mathf.Sin(t * 1840f * Mathf.PI * 2f)) * env * 0.25f;
            }),
            UiSoundKind.Step => BuildTone("UiStep", 0.028f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 110f);
                return Mathf.Sin(t * 1240f * Mathf.PI * 2f) * env * 0.2f;
            }),
            UiSoundKind.Tab => BuildTone("UiTab", 0.065f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 48f);
                float freq = Mathf.Lerp(580f, 760f, t / d);
                return (Mathf.Sin(t * freq * Mathf.PI * 2f) + 0.25f * Mathf.Sin(t * freq * 3f * Mathf.PI * 2f)) * env * 0.22f;
            }),
            UiSoundKind.Cancel => BuildTone("UiCancel", 0.11f, (t, d) =>
            {
                float env = Mathf.Exp(-t * 28f);
                float freq = Mathf.Lerp(520f, 340f, t / d);
                return (Mathf.Sin(t * freq * Mathf.PI * 2f) + 0.2f * Mathf.Sin(t * freq * 2f * Mathf.PI * 2f)) * env * 0.24f;
            }),
            UiSoundKind.Confirm => BuildSequence("UiConfirm", 0.22f, new[] { 587.33f, 880f }, new[] { 0f, 0.06f }, 0.24f, 18f),
            UiSoundKind.Equip => BuildSequence("UiEquip", 0.18f, new[] { 784f, 1174.66f }, new[] { 0f, 0.045f }, 0.22f, 24f),
            UiSoundKind.Alert => BuildSequence("UiAlert", 0.34f, new[] { 660f, 523.25f, 660f }, new[] { 0f, 0.1f, 0.2f }, 0.26f, 14f),
            UiSoundKind.Victory => BuildSequence("UiVictory", 0.56f, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, new[] { 0f, 0.09f, 0.18f, 0.28f }, 0.28f, 7.5f),
            UiSoundKind.Defeat => BuildSequence("UiDefeat", 0.56f, new[] { 392f, 349.23f, 311.13f, 261.63f }, new[] { 0f, 0.12f, 0.24f, 0.36f }, 0.26f, 6.5f),
            _ => null,
        };

        if (clip != null) s_clips[kind] = clip;
        return clip;
    }

    private delegate float SampleBuilder(float time, float duration);

    private static AudioClip BuildTone(string clipName, float duration, SampleBuilder builder)
    {
        int samples = Mathf.Max(1, Mathf.CeilToInt(SampleRate * duration));
        var data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float fadeIn = Mathf.Clamp01(t / 0.003f);
            float fadeOut = Mathf.Clamp01((duration - t) / 0.008f);
            data[i] = Mathf.Clamp(builder(t, duration) * fadeIn * fadeOut, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
        clip.hideFlags = HideFlags.HideAndDontSave;
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip BuildSequence(
        string clipName,
        float duration,
        float[] frequencies,
        float[] starts,
        float amplitude,
        float decay)
    {
        return BuildTone(clipName, duration, (t, _) =>
        {
            float sum = 0f;
            for (int n = 0; n < frequencies.Length; n++)
            {
                float dt = t - starts[n];
                if (dt < 0f) continue;

                float env = Mathf.Exp(-dt * decay) * Mathf.Clamp01(dt / 0.004f);
                float f = frequencies[n];
                sum += (Mathf.Sin(dt * f * Mathf.PI * 2f) + 0.28f * Mathf.Sin(dt * f * 2f * Mathf.PI * 2f)) * env;
            }

            return sum * amplitude;
        });
    }

    private sealed class UiSoundLifetime : MonoBehaviour
    {
        public System.Action OnQuit;
        private void OnApplicationQuit() => OnQuit?.Invoke();
    }
}
