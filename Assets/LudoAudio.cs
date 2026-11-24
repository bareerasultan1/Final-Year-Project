using UnityEngine;

public sealed partial class LudoDice
{
    private enum Cue { Select, Start, Roll, Land, Hop, Capture, Home, Pass, Countdown, Win, Draw }

    private AudioSource effectsSource;
    private AudioClip[] effects;
    private int lastCountdownCue;

    private void InitializeAudio()
    {
        effectsSource = gameObject.AddComponent<AudioSource>();
        effectsSource.playOnAwake = false;
        effectsSource.spatialBlend = 0;
        effectsSource.volume = 0.8f;
        var cues = (Cue[])System.Enum.GetValues(typeof(Cue));
        effects = new AudioClip[cues.Length];
        foreach (Cue cue in cues)
            effects[(int)cue] = Resources.Load<AudioClip>($"LudoAudio/{cue}");
    }

    private void PlayCue(Cue cue)
    {
        if (effectsSource != null && effects?[(int)cue] is AudioClip clip)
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
