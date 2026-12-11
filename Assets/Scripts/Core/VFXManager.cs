using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Core
{
    /// <summary>
    /// Zero-allocation pooled VFX manager driving splash particles, liquid droplets,
    /// tube completion sparkles, and victory confetti on the VFX sorting layer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VFXManager : MonoBehaviour, IVfxFeedbackPlayer
    {
        private struct ActiveParticleEntry
        {
            public ParticleSystem System;
            public ObjectPool<ParticleSystem> OwnerPool;
            public float ExpireTime;
        }

        [Header("VFX Prefabs")]
        [SerializeField] private ParticleSystem splashPrefab;
        [SerializeField] private ParticleSystem dropletPrefab;
        [SerializeField] private ParticleSystem bubbleBurstPrefab;
        [SerializeField] private ParticleSystem victoryConfettiPrefab;
        [SerializeField] private Transform poolRoot;

        private readonly List<ActiveParticleEntry> _activeEntries = new List<ActiveParticleEntry>(32);

        private ObjectPool<ParticleSystem> _splashPool;
        private ObjectPool<ParticleSystem> _dropletPool;
        private ObjectPool<ParticleSystem> _bubblePool;
        private ParticleSystem _confettiInstance;
        private bool _poolsInitialized;

        private void Awake()
        {
            if (poolRoot == null)
                poolRoot = transform;

            InitializePools();
            GameServices.Vfx = this;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(GameServices.Vfx, this))
                GameServices.Vfx = null;
        }

        private void Update()
        {
            if (_activeEntries.Count == 0)
                return;

            float now = Time.time;
            for (int i = _activeEntries.Count - 1; i >= 0; i--)
            {
                ActiveParticleEntry entry = _activeEntries[i];
                if (entry.System == null || now >= entry.ExpireTime)
                {
                    if (entry.System != null)
                        entry.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    entry.OwnerPool?.Release(entry.System);
                    _activeEntries.RemoveAt(i);
                }
            }
        }

        public void ConfigurePrefabs(
            ParticleSystem splash,
            ParticleSystem droplet,
            ParticleSystem bubbleBurst,
            ParticleSystem victoryConfetti)
        {
            splashPrefab = splash;
            dropletPrefab = droplet;
            bubbleBurstPrefab = bubbleBurst;
            victoryConfettiPrefab = victoryConfetti;
            _poolsInitialized = false;
            InitializePools();
        }

        public void PlaySelectionBurst(Vector3 worldPos, Color color)
        {
            InitializePools();
            SpawnPooled(_bubblePool, worldPos, color, 0.7f);
        }

        public void SpawnDroplet(Vector3 worldPos, Color color)
        {
            InitializePools();
            SpawnPooled(_dropletPool, worldPos, color, 0.65f);
        }

        public void PlaySplash(Vector3 worldPos, Color color, float intensity = 1f)
        {
            InitializePools();
            ParticleSystem sys = SpawnPooled(_splashPool, worldPos, color, 0.75f);
            if (sys != null)
            {
                var main = sys.main;
                main.startSizeMultiplier = Mathf.Clamp(intensity, 0.5f, 1.5f);
            }
        }

        public void PlayTubeCompletedEffect(Vector3 worldPos, Color color)
        {
            InitializePools();
            SpawnPooled(_bubblePool, worldPos, Color.Lerp(color, Color.white, 0.35f), 1.15f);
        }

        public void PlayVictoryConfetti()
        {
            if (victoryConfettiPrefab == null)
                return;

            if (_confettiInstance == null)
            {
                _confettiInstance = Instantiate(victoryConfettiPrefab, poolRoot);
                _confettiInstance.name = "VictoryConfettiInstance";
            }

            Camera cam = Camera.main;
            Vector3 topPos = cam != null
                ? new Vector3(cam.transform.position.x, cam.transform.position.y + cam.orthographicSize * 0.65f, 0f)
                : new Vector3(0f, 4.5f, 0f);

            _confettiInstance.transform.position = topPos;
            _confettiInstance.gameObject.SetActive(true);
            _confettiInstance.Clear(true);
            _confettiInstance.Play(true);
        }

        public void StopAllVfx()
        {
            for (int i = _activeEntries.Count - 1; i >= 0; i--)
            {
                ActiveParticleEntry entry = _activeEntries[i];
                if (entry.System != null)
                    entry.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                entry.OwnerPool?.Release(entry.System);
            }
            _activeEntries.Clear();

            if (_confettiInstance != null)
                _confettiInstance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void InitializePools()
        {
            if (_poolsInitialized)
                return;

            _poolsInitialized = true;
            if (splashPrefab != null)
                _splashPool = new ObjectPool<ParticleSystem>(splashPrefab, poolRoot, 6);
            if (dropletPrefab != null)
                _dropletPool = new ObjectPool<ParticleSystem>(dropletPrefab, poolRoot, 8);
            if (bubbleBurstPrefab != null)
                _bubblePool = new ObjectPool<ParticleSystem>(bubbleBurstPrefab, poolRoot, 6);
        }

        private ParticleSystem SpawnPooled(ObjectPool<ParticleSystem> pool, Vector3 worldPos, Color color, float lifetimeSeconds)
        {
            if (pool == null)
                return null;

            ParticleSystem ps = pool.Get(worldPos, Quaternion.identity);
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(
                Color.Lerp(color, Color.white, 0.2f),
                Color.Lerp(color, Color.white, 0.65f));

            ps.Clear(true);
            ps.Play(true);

            _activeEntries.Add(new ActiveParticleEntry
            {
                System = ps,
                OwnerPool = pool,
                ExpireTime = Time.time + lifetimeSeconds
            });

            return ps;
        }
    }
}
