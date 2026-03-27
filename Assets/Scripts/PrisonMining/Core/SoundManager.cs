using System.Collections.Generic;
using UnityEngine;

namespace PrisonMining.Core
{
    /// <summary>
    /// 게임 전역 사운드 관리.
    /// Resources/SFX 폴더의 AudioClip을 이름으로 재생합니다.
    ///
    /// 단발음            : PlayOneShot("ClipName")
    /// 피치 지정          : PlayPitched("ClipName", pitch)
    /// 피치 에스컬레이션   : PlayEscalated("ClipName")
    /// 루프음            : PlayLoop("ClipName") / StopLoop()
    ///
    /// ── 런타임 볼륨 밸런싱 ──
    /// balanceSettings(SoundBalanceSettings 에셋)의 슬라이더를 Play Mode 중
    /// 조절하면 즉시 반영되고, 게임 중단 후에도 값이 저장됩니다.
    /// </summary>
    public class SoundManager : MonoBehaviour
    {
        /// <summary>GameManager.Sound 브리지를 통한 접근.</summary>
        public static SoundManager Instance => GameManager.Sound;

        [Header("마스터 볼륨")]
        [Range(0f, 1f)] public float sfxVolume  = 1f;
        [Range(0f, 1f)] public float loopVolume = 0.6f;

        [Header("클립별 볼륨 배율")]
        [Tooltip("SoundBalanceSettings 에셋. Play Mode 중 수정해도 중단 후 저장됩니다.")]
        [SerializeField] private SoundBalanceSettings _balanceSettings;

        [Header("피치 에스컬레이션")]
        [Tooltip("에스컬레이션 시작 피치 (원본 1.0 보다 낮게)")]
        public float pitchEscalateStart    = 0.8f;
        [Tooltip("재생마다 증가하는 피치 폭")]
        public float pitchEscalateStep     = 0.06f;
        [Tooltip("최대 피치")]
        public float pitchEscalateMax      = 1.5f;
        [Tooltip("마지막 재생 후 이 시간(초) 경과 시 피치 초기화")]
        public float pitchEscalateReset    = 0.8f;
        [Tooltip("에스컬레이션 재생 최소 간격(초). 날아오는 시간과 무관한 고정 간격.")]
        public float pitchEscalateInterval = 0.1f;

        private AudioSource _sfxSource;
        private AudioSource _loopSource;
        private readonly Dictionary<string, AudioClip>  _clips          = new();
        private readonly Dictionary<string, PitchState> _pitchStates    = new();
        private readonly HashSet<string>                _frameDedupSet  = new();

        private class PitchState
        {
            public float pitch;
            public float lastPlayTime = -999f;
            public float lastCallTime = -999f;
        }

        private void LateUpdate()
        {
            _frameDedupSet.Clear();
        }

        private void Awake()
        {
            _sfxSource             = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;

            _loopSource             = gameObject.AddComponent<AudioSource>();
            _loopSource.loop        = true;
            _loopSource.playOnAwake = false;

            foreach (var clip in Resources.LoadAll<AudioClip>("SFX"))
                _clips[clip.name] = clip;
        }

        // ─────────────────────────────────────────
        // Public API
        // ─────────────────────────────────────────

        /// <summary>단발 효과음 재생. 같은 프레임에 동일 클립이 중복 호출되면 첫 번째만 재생됩니다.</summary>
        public void PlayOneShot(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            if (!_frameDedupSet.Add(clipName)) return;
            if (!_clips.TryGetValue(clipName, out var clip)) return;
            _sfxSource.PlayOneShot(clip, sfxVolume * GetVolumeMultiplier(clipName));
        }

        /// <summary>단발 효과음 재생. 호출자가 추가 배율을 직접 지정합니다. 프레임 내 중복 제한 적용.</summary>
        public void PlayOneShot(string clipName, float volumeScale)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            if (!_frameDedupSet.Add(clipName)) return;
            if (!_clips.TryGetValue(clipName, out var clip)) return;
            _sfxSource.PlayOneShot(clip, sfxVolume * GetVolumeMultiplier(clipName) * volumeScale);
        }

        /// <summary>
        /// 지정 피치로 단발 효과음 재생. pitch=2f 이면 2배속.
        /// 프레임 내 동일 클립 중복 제한 적용.
        /// </summary>
        public void PlayPitched(string clipName, float pitch)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            if (!_frameDedupSet.Add(clipName)) return;
            if (!_clips.TryGetValue(clipName, out var clip)) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, sfxVolume * GetVolumeMultiplier(clipName));
            _sfxSource.pitch = 1f;
        }

        /// <summary>
        /// 피치 에스컬레이션 재생.
        /// - 처음 재생: pitchEscalateStart (원본보다 낮은 피치)
        /// - 매 재생마다 pitchEscalateStep 씩 상승 → pitchEscalateMax 상한
        /// - pitchEscalateReset 초 동안 재생 없으면 피치 초기화
        /// - 재생 간격은 pitchEscalateInterval 로 고정 (날아오는 시간과 무관)
        /// 클립별 볼륨 배율 자동 적용.
        /// </summary>
        public void PlayEscalated(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            if (!_clips.TryGetValue(clipName, out var clip)) return;

            if (!_pitchStates.TryGetValue(clipName, out var state))
            {
                state = new PitchState { pitch = pitchEscalateStart };
                _pitchStates[clipName] = state;
            }

            float now = Time.time;

            if (now - state.lastCallTime > pitchEscalateReset)
                state.pitch = pitchEscalateStart;

            state.lastCallTime = now;

            if (now - state.lastPlayTime < pitchEscalateInterval) return;

            state.lastPlayTime = now;
            _sfxSource.pitch   = state.pitch;
            _sfxSource.PlayOneShot(clip, sfxVolume * GetVolumeMultiplier(clipName));
            _sfxSource.pitch   = 1f;

            state.pitch = Mathf.Min(state.pitch + pitchEscalateStep, pitchEscalateMax);
        }

        /// <summary>루프 효과음 재생. 같은 클립이 이미 재생 중이면 무시합니다.</summary>
        public void PlayLoop(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            if (!_clips.TryGetValue(clipName, out var clip)) return;
            if (_loopSource.clip == clip && _loopSource.isPlaying) return;
            _loopSource.clip   = clip;
            _loopSource.volume = loopVolume * GetVolumeMultiplier(clipName);
            _loopSource.Play();
        }

        /// <summary>루프 효과음 정지.</summary>
        public void StopLoop()
        {
            if (_loopSource.isPlaying) _loopSource.Stop();
        }

        // ─────────────────────────────────────────
        // 내부 유틸리티
        // ─────────────────────────────────────────

        private float GetVolumeMultiplier(string clipName)
            => _balanceSettings != null ? _balanceSettings.GetMultiplier(clipName) : 1f;
    }
}
