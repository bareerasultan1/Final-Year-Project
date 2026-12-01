using UnityEngine;

public sealed partial class LudoDice
{
    private enum Cue { Select, Start, Roll, Land, Hop, Capture, Home, Pass, Countdown, Win, Draw }

    private AudioSource effectsSource;
    private AudioClip[] effects;
    private int lastCountdownCue;

    private void InitializeAudio()
    {
        effectsSource = GetComponent<AudioSource>();
        if (effectsSource == null)
            effectsSource = gameObject.AddComponent<AudioSource>();
        effectsSource.playOnAwake = false;
        effectsSource.spatialBlend = 0;
        effectsSource.volume = 0.8f;
        var cues = (Cue[])System.Enum.GetValues(typeof(Cue));
        effects = new AudioClip[cues.Length];
        foreach (Cue cue in cues)
        {
            AudioClip clip = Resources.Load<AudioClip>($"LudoAudio/{cue}");
            if (clip == null)
            {
                Debug.LogWarning($"Could not load Ludo sound: {cue}.", this);
                continue;
            }

            effects[(int)cue] = clip;
            if (clip.loadState == AudioDataLoadState.Unloaded && !clip.LoadAudioData())
                Debug.LogWarning($"Could not prepare Ludo sound: {cue}.", this);
        }
    }

    private void PlayCue(Cue cue)
    {
        // The editor can reload scripts during a match without rerunning Awake.
        if (effectsSource == null || effects == null)
            InitializeAudio();

        AudioClip clip = effects[(int)cue];
        if (clip != null)
            effectsSource.PlayOneShot(clip);
    }

    private void UpdateCountdownCue()
    {
        int seconds = Mathf.CeilToInt((float)(matchDeadline - Time.unscaledTimeAsDouble));
        if (seconds <= 5 && seconds != lastCountdownCue)
        {
            lastCountdownCue = seconds;
            PlayCue(Cue.Countdown);
        }
    }
}
