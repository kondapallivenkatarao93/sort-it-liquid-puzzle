using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SortIt.Core
{
    /// <summary>
    /// Pooled, WebGL-safe audio manager supporting SFX pooling, looping pour stream audio,
    /// ambient music, and first-interaction audio unlock.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour, IGameAudioPlayer
    {
        private const int SfxPoolSize = 8;

        [Header("Mixer Volumes")]
        [SerializeField] [Range(0f, 1f)] private float sfxVolume = 0.85f;
        [SerializeField] [Range(0f, 1f)] private float musicVolume = 0.42f;
        [SerializeField] [Range(0f, 1f)] private float pourLoopVolume = 0.55f;

        [Header("Audio Clips")]
        [SerializeField] private AudioClip tubeSelectClip;
        [SerializeField] private AudioClip tubeDeselectClip;
        [SerializeField] private AudioClip pourStartClip;
        [SerializeField] private AudioClip liquidFlowLoopClip;
        [SerializeField] private AudioClip liquidSplashClip;
        [SerializeField] private AudioClip invalidMoveClip;
        [SerializeField] private AudioClip undoClip;
        [SerializeField] private AudioClip restartClip;
        [SerializeField] private AudioClip addTubeClip;
        [SerializeField] private AudioClip buttonClickClip;
        [SerializeField] private AudioClip tubeCompleteClip;
        [SerializeField] private AudioClip levelCompleteClip;
        [SerializeField] private AudioClip backgroundMusicClip;

        private readonly List<AudioSource> _sfxSources = new List<AudioSource>(SfxPoolSize);
        private AudioSource _musicSource;
        private AudioSource _pourLoopSource;
        private int _nextSfxIndex;
        private bool _soundEnabled = true;
        private bool _musicEnabled = true;
        private bool _audioUnlocked;

        public static AudioManager Instance { get; private set; }

        public bool SoundEnabled => _soundEnabled;
        public bool MusicEnabled => _musicEnabled;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (transform.parent == null)
                DontDestroyOnLoad(gameObject);
            InitializeSources();
            GameServices.Audio = this;

#if !UNITY_WEBGL || UNITY_EDITOR
            _audioUnlocked = true;
#endif
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (ReferenceEquals(GameServices.Audio, this))
                GameServices.Audio = null;
        }

        private void Update()
        {
            if (!_audioUnlocked && Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
                UnlockWebAudio();
        }

        public void ConfigureClips(
            AudioClip select,
            AudioClip deselect,
            AudioClip pourStart,
            AudioClip flowLoop,
            AudioClip splash,
            AudioClip invalid,
            AudioClip undo,
            AudioClip restart,
            AudioClip addTube,
            AudioClip click,
            AudioClip tubeDone,
            AudioClip levelDone,
            AudioClip bgm)
        {
            tubeSelectClip = select;
            tubeDeselectClip = deselect;
            pourStartClip = pourStart;
            liquidFlowLoopClip = flowLoop;
            liquidSplashClip = splash;
            invalidMoveClip = invalid;
            undoClip = undo;
            restartClip = restart;
            addTubeClip = addTube;
            buttonClickClip = click;
            tubeCompleteClip = tubeDone;
            levelCompleteClip = levelDone;
            backgroundMusicClip = bgm;

            EnsureMusicState();
        }

        public void ApplySettings(bool soundEnabled, bool musicEnabled)
        {
            _soundEnabled = soundEnabled;
            _musicEnabled = musicEnabled;

            if (!_soundEnabled)
                StopPourLoop();

            EnsureMusicState();
        }

        public void UnlockWebAudio()
        {
            if (_audioUnlocked)
                return;

            _audioUnlocked = true;
            EnsureMusicState();
        }

        public void PlaySfx(GameSfxType sfx)
        {
            UnlockWebAudio();
            if (!_soundEnabled)
                return;

            AudioClip clip = GetClipForType(sfx);
            if (clip == null)
                return;

            AudioSource src = GetNextSfxSource();
            if (src == null)
                return;

            src.pitch = sfx == GameSfxType.LiquidSplash || sfx == GameSfxType.TubeSelect
                ? Random.Range(0.96f, 1.05f)
                : 1f;
            src.volume = sfxVolume;
            src.clip = clip;
            src.Play();
        }

        public void StartPourLoop(float durationSeconds)
        {
            UnlockWebAudio();
            if (!_soundEnabled || liquidFlowLoopClip == null || _pourLoopSource == null)
                return;

            _pourLoopSource.clip = liquidFlowLoopClip;
            _pourLoopSource.volume = pourLoopVolume * sfxVolume;
            _pourLoopSource.loop = true;
            _pourLoopSource.Play();
        }

        public void StopPourLoop()
        {
            if (_pourLoopSource != null && _pourLoopSource.isPlaying)
                _pourLoopSource.Stop();
        }

        private void EnsureMusicState()
        {
            if (_musicSource == null)
                return;

            if (_musicEnabled && _audioUnlocked && backgroundMusicClip != null)
            {
                if (_musicSource.clip != backgroundMusicClip)
                    _musicSource.clip = backgroundMusicClip;

                _musicSource.volume = musicVolume;
                _musicSource.loop = true;
                if (!_musicSource.isPlaying)
                    _musicSource.Play();
            }
            else if (_musicSource.isPlaying)
            {
                _musicSource.Pause();
            }
        }

        private void InitializeSources()
        {
            if (_sfxSources.Count > 0)
                return;

            for (int i = 0; i < SfxPoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                _sfxSources.Add(src);
            }

            _pourLoopSource = gameObject.AddComponent<AudioSource>();
            _pourLoopSource.playOnAwake = false;
            _pourLoopSource.loop = true;
            _pourLoopSource.spatialBlend = 0f;

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.volume = musicVolume;
        }

        private AudioSource GetNextSfxSource()
        {
            if (_sfxSources.Count == 0)
                InitializeSources();

            for (int i = 0; i < _sfxSources.Count; i++)
            {
                int idx = (_nextSfxIndex + i) % _sfxSources.Count;
                if (!_sfxSources[idx].isPlaying)
                {
                    _nextSfxIndex = (idx + 1) % _sfxSources.Count;
                    return _sfxSources[idx];
                }
            }

            AudioSource fallback = _sfxSources[_nextSfxIndex];
            _nextSfxIndex = (_nextSfxIndex + 1) % _sfxSources.Count;
            fallback.Stop();
            return fallback;
        }

        private AudioClip GetClipForType(GameSfxType sfx)
        {
            switch (sfx)
            {
                case GameSfxType.TubeSelect: return tubeSelectClip;
                case GameSfxType.TubeDeselect: return tubeDeselectClip;
                case GameSfxType.PourStart: return pourStartClip;
                case GameSfxType.LiquidFlow: return liquidFlowLoopClip;
                case GameSfxType.LiquidSplash: return liquidSplashClip;
                case GameSfxType.InvalidMove: return invalidMoveClip;
                case GameSfxType.Undo: return undoClip;
                case GameSfxType.Restart: return restartClip;
                case GameSfxType.AddTube: return addTubeClip;
                case GameSfxType.ButtonClick: return buttonClickClip;
                case GameSfxType.TubeComplete: return tubeCompleteClip;
                case GameSfxType.LevelComplete: return levelCompleteClip;
                default: return null;
            }
        }
    }
}
