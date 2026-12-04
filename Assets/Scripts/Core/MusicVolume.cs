using UnityEngine;

// Put this next to the AudioSource that plays your music, so the menu's MUSIC option controls it.
// The volume you set on the AudioSource stays the loudest it can be.
[RequireComponent(typeof(AudioSource))]
public class MusicVolume : MonoBehaviour
{
    // true = the music keeps playing while the menu is open
    public bool PlayDuringMenu = true;

    private AudioSource _source;
    private float _baseVolume;

    private void Awake()
    {
        _source = GetComponent<AudioSource>();
        _source.ignoreListenerPause = PlayDuringMenu;
        _baseVolume = _source.volume;
    }

    private void Update()
    {
        _source.volume = _baseVolume * GameSettings.Music / GameSettings.MaxVolume;
    }
}
