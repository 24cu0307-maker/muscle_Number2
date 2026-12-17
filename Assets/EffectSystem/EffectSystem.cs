/*━━━━━━━━━*
*@file EffectSystem.cs*
*@brief 名前で管理された演出とTimelineを再生する*
*@author 24cu0312 久場洸太*
*@date 2026/07/28*
*最終更新日 2026/07/28*
*@remarks ポーズ判定やイベントから指定された会場演出を再生*
*━━━━━━━━━*/

using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Serialization;
using UnityEngine.UI;
using CameraEffectTimeline;
using UnityEngine.VFX;

/// <summary>
/// 名前ごとに再生する演出設定です。
/// </summary>
[System.Serializable]
public struct SEffectData
{
    [FormerlySerializedAs("s_meffectName")]
    [SerializeField] private string m_effectName;                    //演出を識別する名前

    [Header("Timing")]
    [Tooltip("PlayEffectが呼ばれてから、このエフェクトを再生するまでの待ち時間（秒）。")]
    [Min(0.0f)]
    [FormerlySerializedAs("m_playDelay")]
    [SerializeField] private float m_playDelaySeconds;               //再生開始までの待ち時間

    [FormerlySerializedAs("pa_mparticles")]
    [SerializeField] private ParticleSystem[] m_particles;           //同時再生するパーティクル群
    [FormerlySerializedAs("as_maudioSources")]
    [SerializeField] private AudioSource[] m_audioSources;           //同時再生する音声群
    [FormerlySerializedAs("lc_mlightControllers")]
    [SerializeField] private LightController[] m_lightControllers;   //同時再生するライト制御群

    [Header("Placement (Optional)")]
    [Tooltip("条件付き演出の位置指定で移動するRoot。未設定時はParticleのTransformを移動します。")]
    [SerializeField] private Transform m_positionRoot;               //位置指定時に移動するRoot

    [Header("VFX Graph")]
    [Tooltip("このエフェクトと同時に再生するVFX Graphです。")]
    [SerializeField] private VisualEffect[] m_visualEffects; //同時再生するVFX Graph群

    [Header("Timeline (Optional)")]
    [Tooltip("設定すると、個別のParticle/Audio/Light/Cameraより優先してこのTimelineを再生します。")]
    [FormerlySerializedAs("m_timeline")]
    [SerializeField] private PlayableAsset m_timeline;               //優先再生するTimeline
    [Tooltip("このTimeline専用のDirector。未設定の場合はEffectSystem共通Directorを使用します。")]
    [SerializeField] private PlayableDirector m_director;             //Timeline専用Director

    [Header("Screen Strobe (Optional)")]
    [Tooltip("演出開始時に画面全体を点滅させます。")]
    [SerializeField] private bool b_m_useStrobe;
    [SerializeField] private Color m_strobeColor;
    [Min(0.05f)] [SerializeField] private float m_strobeDurationSeconds;
    [Min(1)] [SerializeField] private int m_strobeFlashCount;
    [Range(0.0f, 1.0f)] [SerializeField] private float m_strobeMaximumAlpha;

    [Header("Camera Shake (Optional)")]
    [Tooltip("演出開始時に現在のカメラへ加算式の揺れを適用します。")]
    [SerializeField] private bool b_m_useCameraShake;
    [Min(0.05f)] [SerializeField] private float m_cameraShakeDurationSeconds;
    [Min(0.0f)] [SerializeField] private float m_cameraShakeStrength;
    [Min(0.1f)] [SerializeField] private float m_cameraShakeFrequency;

    [Header("Voltage Connect (Optional)")]
    [Tooltip("ONにすると、会場Voltageに応じてParticle・Audio・Light・Strobe・Camera Shakeの強さを変化させます。")]
    [SerializeField] private bool b_m_voltageConnect;
    [Tooltip("横軸がVoltage（0～1）、縦軸が演出強度の倍率です。")]
    [SerializeField] private AnimationCurve m_voltageMultiplierCurve;

    public string EffectName
    {
        get
        {
            return m_effectName;
        }
    }

    public float PlayDelay
    {
        get
        {
            return Mathf.Max(0.0f, m_playDelaySeconds);
        }
    }

    public ParticleSystem[] Particles
    {
        get
        {
            return m_particles;
        }
    }

    public AudioSource[] AudioSources
    {
        get
        {
            return m_audioSources;
        }
    }

    public LightController[] LightControllers
    {
        get
        {
            return m_lightControllers;
        }
    }

    public Transform PositionRoot
    {
        get
        {
            return m_positionRoot;
        }
    }

    public VisualEffect[] VisualEffects
    {
        get
        {
            return m_visualEffects;
        }
    }

    public PlayableAsset Timeline
    {
        get
        {
            return m_timeline;
        }
    }

    public PlayableDirector Director
    {
        get
        {
            return m_director;
        }
    }

    public bool UsesStrobe => b_m_useStrobe;
    public Color StrobeColor => m_strobeColor;
    public float StrobeDuration => Mathf.Max(0.05f, m_strobeDurationSeconds);
    public int StrobeFlashCount => Mathf.Max(1, m_strobeFlashCount);
    public float StrobeMaximumAlpha => Mathf.Clamp01(m_strobeMaximumAlpha);
    public bool UsesCameraShake => b_m_useCameraShake;
    public float CameraShakeDuration => Mathf.Max(0.05f, m_cameraShakeDurationSeconds);
    public float CameraShakeStrength => Mathf.Max(0.0f, m_cameraShakeStrength);
    public float CameraShakeFrequency => Mathf.Max(0.1f, m_cameraShakeFrequency);
    public bool UsesVoltageConnect => b_m_voltageConnect;

    public float EvaluateVoltageMultiplier(float _normalizedVoltage)
    {
        if (!b_m_voltageConnect)
        {
            return 1.0f;
        }
        if (m_voltageMultiplierCurve == null)
        {
            return Mathf.Lerp(0.5f,
                1.5f,
                Mathf.Clamp01(_normalizedVoltage));
        }

        return Mathf.Max(
            0.0f,
            m_voltageMultiplierCurve.Evaluate(Mathf.Clamp01(_normalizedVoltage)));
    }
}

/// <summary>
/// パーティクル、サウンド、ライト、カメラ、Timelineを名前でまとめて再生します。
/// </summary>
public class EffectSystem : MonoBehaviour
{
    private const float EMinimumDelaySeconds = 0.0f;                 //待ち時間の最小値
    private const double ETimelineStartSeconds = 0.0;                //Timelineの再生開始位置

    // 演出名に対応する設定一覧。
    [Header("Effects")]
    [Tooltip("個別エフェクトを一元管理するEffectList。")]
    [SerializeField] private EffectList m_effectList;
    [FormerlySerializedAs("m_effectDatas")]
    [FormerlySerializedAs("EffectDatas")]
    [SerializeField] private SEffectData[] m_legacyEffectDatas;      //以前に作成したSceneの演出設定も再生対象に含める

    [Header("Camera Timeline Binding")]
    [Tooltip("通常TimelineにCameraEffectTrackがある場合のScene参照と復元を担当します。")]
    [SerializeField] private CameraEffectPlayer m_cameraEffectPlayer; //Camera TrackのBindingと復元担当

    [Header("Timeline")]
    [Tooltip("EffectDataに設定したTimelineを再生する共通Director。")]
    [FormerlySerializedAs("m_effectDirector")]
    [SerializeField] private PlayableDirector m_effectDirector;      //Timeline演出用Director

    [Tooltip("揺らすCamera。未設定時はMain Camera、次にScene内Cameraを自動取得します。")]
    [SerializeField] private Camera m_cameraShakeTarget;

    [Header("Voltage")]
    [Tooltip("Voltage Connectで参照する会場Voltage。未設定時はSceneから自動取得します。")]
    [SerializeField] private VenueVoltageSystem m_venueVoltageSystem;

    private bool b_m_isPlayEffect = true;                            //対象演出が再生を完了したか
    private readonly HashSet<PlayableDirector> m_playingDirectors =
        new HashSet<PlayableDirector>(); //現在再生中のDirector一覧

    private string m_nowplayEffectName = ""; //旧APIの再生状態確認で照合する、最後に要求されたEffect名
    private Coroutine m_strobeCoroutine;
    private Coroutine m_cameraShakeCoroutine;
    private Image m_strobeImage;
    private Camera m_activeShakeCamera;
    private Vector2 m_cameraProjectionOffset;
    private Matrix4x4 m_originalProjectionMatrix;
    private bool b_m_projectionOffsetApplied;
    private CinemachineBrain m_activeShakeBrain;
    private Vector3 m_appliedCinemachineShakeOffset;
    private readonly Dictionary<ParticleSystem, float> m_particleRateOverTimeBaselines =
        new Dictionary<ParticleSystem, float>();
    private readonly Dictionary<ParticleSystem, float> m_particleRateOverDistanceBaselines =
        new Dictionary<ParticleSystem, float>();
    private readonly Dictionary<AudioSource, float> m_audioVolumeBaselines =
        new Dictionary<AudioSource, float>();

    /// <summary>
    /// Scene読込時に自動再生された演出用Particleを、最初の描画前に停止します。
    /// Music Nodeから明示的に再生されたParticleは以降通常どおり動作します。
    /// </summary>
    private IEnumerator Start()
    {
        yield return null; //全ParticleSystemのPlay On Awake適用を待つ

        ParticleSystem[] sceneParticles = FindObjectsByType<ParticleSystem>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < sceneParticles.Length; ++i)
        {
            ParticleSystem particle = sceneParticles[i]; // 再生を切り替えるパーティクル。
            if (particle == null || !particle.main.playOnAwake)
            {
                continue;
            }

            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    /// <summary>
    /// 登録されている演出設定を取得します。
    /// </summary>
    public SEffectData[] GetEffectDatas()
    {
        if (m_effectList != null
            && m_effectList.Effects != null
            && m_effectList.Effects.Length > 0)
        {
            return m_effectList.Effects;
        }

        return m_legacyEffectDatas;
    }

    /// <summary>
    /// 既存コード向けの演出完了状態を取得します。
    /// </summary>
    public bool IsPlayEffect()
    {
        return b_m_isPlayEffect;
    }

    /// <summary>
    /// 旧再生入口です。演出経路を限定するため、現在は再生しません。
    /// </summary>
    public void PlayEffect(string _effectname)
    {
        Debug.LogWarning(
            $"「{_effectname}」の直接再生を停止しました。"
            + "MusicNodeまたはConditionalEffectManagerから設定してください。",
            this);
    }

    /// <summary>MusicNodeEditorで設定した|区切りの演出だけを再生します。</summary>
    public void PlayMusicNodeEffects(string _effectNames)
    {
        if (string.IsNullOrWhiteSpace(_effectNames))
        {
            return;
        }

        string[] effectNames = _effectNames.Split('|'); // 選択・再生に使う演出名の一覧。
        for (int i = 0; i < effectNames.Length; ++i)
        {
            string effectName = effectNames[i].Trim(); // 一覧から再生対象を特定する演出名。
            if (!string.IsNullOrEmpty(effectName))
            {
                PlayNamedEffect(effectName);
            }
        }
    }

    /// <summary>条件付き演出管理クラスから指定された演出を再生します。</summary>
    public void PlayConditionalEffect(string _effectName)
    {
        PlayNamedEffect(_effectName);
    }

    /// <summary>許可された経路から渡された名前付き演出を再生します。</summary>
    private void PlayNamedEffect(string _effectname)
    {
        SEffectData[] effectDatas = GetEffectDatas(); // 再生対象を絞り込む演出設定の一覧。
        // 再生対象を絞り込む演出設定の一覧が未設定の状態で参照しないようにします。
        if (effectDatas == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        foreach (SEffectData effectData in effectDatas)
        {
            if (effectData.EffectName != _effectname)
            {
                continue;
            }

            ScheduleEffect(effectData);

            m_nowplayEffectName = effectData.EffectName;
            return;
        }

        Debug.LogWarning($"EffectSystemに「{_effectname}」という名前の演出がありません。", this);
    }

    /// <summary>
    /// 指定したWorld座標へ演出を配置して再生します。
    /// </summary>
    public void PlayConditionalEffectAt(string _effectname, Vector3 _position)
    {
        SEffectData[] effectDatas = GetEffectDatas(); // 再生対象を絞り込む演出設定の一覧。
        // 再生対象を絞り込む演出設定の一覧が未設定の状態で参照しないようにします。
        if (effectDatas == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        for (int i = 0; i < effectDatas.Length; ++i)
        {
            if (effectDatas[i].EffectName != _effectname)
            {
                continue;
            }

            ApplyEffectPosition(effectDatas[i], _position);
            ScheduleEffect(effectDatas[i]);
            m_nowplayEffectName = effectDatas[i].EffectName;
            return;
        }

        Debug.LogWarning($"EffectSystemに「{_effectname}」という名前の演出がありません。", this);
    }

    /// <summary>専用Rootを優先し、未設定時はParticleとVFXの位置を揃えます。</summary>
    private static void ApplyEffectPosition(
        SEffectData _effect,
        Vector3 _position)
    {
        if (_effect.PositionRoot != null)
        {
            _effect.PositionRoot.position = _position;
            return;
        }

        ParticleSystem[] particles = _effect.Particles; // 再生を切り替えるパーティクルの一覧。
        if (particles != null)
        {
            for (int i = 0; i < particles.Length; ++i)
            {
                if (particles[i] != null)
                {
                    particles[i].transform.position = _position;
                }
            }
        }

        VisualEffect[] visualEffects = _effect.VisualEffects; // 再生を切り替えるVFX Graphの一覧。
        if (visualEffects != null)
        {
            for (int i = 0; i < visualEffects.Length; ++i)
            {
                if (visualEffects[i] != null)
                {
                    visualEffects[i].transform.position = _position;
                }
            }
        }
    }

    /// <summary>
    /// 指定された演出が再生中か確認します。
    /// </summary>
    public void IsEffectPlay(string _effectname)
    {
        b_m_isPlayEffect = true;
        SEffectData[] effectDatas = GetEffectDatas(); // 再生対象を絞り込む演出設定の一覧。
        // 再生対象を絞り込む演出設定の一覧が未設定の状態で参照しないようにします。
        if (effectDatas == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        foreach (SEffectData effectData in effectDatas)
        {
            if (effectData.EffectName != _effectname)
            {
                continue;
            }

            b_m_isPlayEffect = !HasPlayingEffect(effectData);
            return;
        }
    }

    /// <summary>
    /// 直前に始めた会場演出がまだ続いているかを、ゲーム進行側が確認するために返します。
    /// 引数なしで呼ばれる既存Sceneの設定を壊さないよう、最後に指定された演出を対象にします。
    /// </summary>
    public void IsEffectPlay()
    {
        SEffectData[] effectDatas = GetEffectDatas(); // 再生対象を絞り込む演出設定の一覧。
        // 再生対象を絞り込む演出設定の一覧が未設定の状態で参照しないようにします。
        if (effectDatas == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        if (m_nowplayEffectName == "")
        {
            b_m_isPlayEffect = false; 
            
            return;
        }
        foreach (SEffectData effectData in effectDatas)
        {
            if (effectData.EffectName != m_nowplayEffectName)
            {
                continue;
            }
            b_m_isPlayEffect = HasPlayingEffect(effectData);
            return;
        }
    }


    /// <summary>
    /// 再生中のカメラ演出を停止します。
    /// </summary>
    public void StopCameraEffect()
    {
        // カメラ演出の割り当てと復元を行う制御先が未設定の状態で参照しないようにします。
        if (m_cameraEffectPlayer == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        m_cameraEffectPlayer.StopEffect();
    }

    /// <summary>
    /// EffectSystemが再生しているTimelineを停止します。
    /// </summary>
    public void StopEffectTimeline()
    {
        foreach (PlayableDirector director in m_playingDirectors)
        {
            if (director != null)
            {
                director.Stop();
            }
        }
        m_playingDirectors.Clear();

        if (m_effectDirector != null)
        {
            m_effectDirector.Stop();
        }
    }

    /// <summary>確認中を含む、EffectSystem管理下の演出をすべて停止します。</summary>
    public void StopAllEffects()
    {
        StopEffectTimeline();
        if (m_strobeCoroutine != null)
        {
            StopCoroutine(m_strobeCoroutine);
            m_strobeCoroutine = null;
        }
        if (m_strobeImage != null)
        {
            m_strobeImage.color = Color.clear;
        }

        if (m_cameraShakeCoroutine != null)
        {
            StopCoroutine(m_cameraShakeCoroutine);
            m_cameraShakeCoroutine = null;
        }
        CinemachineCore.CameraUpdatedEvent.RemoveListener(
            ApplyCinemachineCameraShake);
        RestoreCinemachineCameraShake();
        Camera.onPreCull -= ApplyCameraProjectionShake;
        Camera.onPostRender -= RestoreCameraProjection;
        RestoreCameraProjection();
        m_activeShakeBrain = null;
        m_activeShakeCamera = null;
        m_cameraProjectionOffset = Vector2.zero;

        SEffectData[] effectDatas = GetEffectDatas(); // 再生対象を絞り込む演出設定の一覧。
        // 再生対象を絞り込む演出設定の一覧が未設定の状態で参照しないようにします。
        if (effectDatas == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }
        for (int i = 0; i < effectDatas.Length; ++i)
        {
            ParticleSystem[] particles = effectDatas[i].Particles; // 再生を切り替えるパーティクルの一覧。
            if (particles != null)
            {
                for (int particleIndex = 0;
                    particleIndex < particles.Length;
                    ++particleIndex)
                {
                    particles[particleIndex]?.Stop(
                        true,
                        ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            AudioSource[] audioSources = effectDatas[i].AudioSources;
            if (audioSources != null)
            {
                for (int audioIndex = 0;
                    audioIndex < audioSources.Length;
                    ++audioIndex)
                {
                    audioSources[audioIndex]?.Stop();
                }
            }

            VisualEffect[] visualEffects = effectDatas[i].VisualEffects; // 再生を切り替えるVFX Graphの一覧。
            if (visualEffects != null)
            {
                for (int visualEffectIndex = 0;
                    visualEffectIndex < visualEffects.Length;
                    ++visualEffectIndex)
                {
                    visualEffects[visualEffectIndex]?.Stop();
                }
            }
        }
    }

    /// <summary>
    /// 設定された待ち時間を適用して演出を予約します。
    /// </summary>
    private void ScheduleEffect(SEffectData _effects)
    {
        if (_effects.PlayDelay <= EMinimumDelaySeconds)
        {
            EffectPlay(_effects);
            return;
        }

        StartCoroutine(PlayEffectAfterDelay(_effects));
    }

    /// <summary>
    /// 指定時間待ってから演出を再生します。
    /// </summary>
    private IEnumerator PlayEffectAfterDelay(SEffectData _effects)
    {
        yield return new WaitForSeconds(_effects.PlayDelay);
        EffectPlay(_effects);
    }

    /// <summary>
    /// Timeline、Particle、VFX、Audio、Lightを一つのEffect項目として同時に再生します。
    /// </summary>
    private void EffectPlay(SEffectData _effects)
    {
        float voltageMultiplier = GetVoltageMultiplier(_effects);
        PlayStrobe(_effects, voltageMultiplier);
        PlayCameraShake(_effects, voltageMultiplier);

        if (_effects.Timeline != null)
        {
            PlayTimeline(_effects.Timeline, _effects.Director);
        }

        PlayParticles(_effects.Particles, voltageMultiplier);
        PlayVisualEffects(_effects.VisualEffects);
        PlayAudioSources(_effects.AudioSources, voltageMultiplier);
        PlayLights(_effects.LightControllers, voltageMultiplier);
    }

    private float GetVoltageMultiplier(SEffectData _effects)
    {
        if (!_effects.UsesVoltageConnect)
        {
            return 1.0f;
        }
        if (m_venueVoltageSystem == null)
        {
            m_venueVoltageSystem = FindFirstObjectByType<VenueVoltageSystem>();
        }

        float normalizedVoltage = 0.0f; // 演出強度の補間に使う正規化済みの盛り上がり。
        if (m_venueVoltageSystem != null)
        {
            normalizedVoltage = m_venueVoltageSystem.NormalizedVoltage;
        }
        return _effects.EvaluateVoltageMultiplier(normalizedVoltage);
    }

    /// <summary>
    /// 指定されたTimelineを先頭から再生します。
    /// Effectごとの専用Directorを優先することで、異なるDirectorのTimelineは同時再生できます。
    /// </summary>
    private void PlayTimeline(
        PlayableAsset _timeline,
        PlayableDirector _director)
    {
        EnsureTimelinePlaybackComponents();
        PlayableDirector director = m_effectDirector; // Timelineの再生先。
        if (_director != null)
        {
            director = _director;
        }
        if (director == null)
        {
            Debug.LogWarning(
                $"「{_timeline.name}」を再生できません。EffectSystemのEffect Directorを設定してください。",
                this);
            return;
        }

        m_playingDirectors.RemoveWhere(
            playingDirector => playingDirector == null
                || playingDirector.state != PlayState.Playing);
        director.Stop();
        director.playableAsset = _timeline;
        director.time = ETimelineStartSeconds;
        if (m_cameraEffectPlayer != null)
        {
            m_cameraEffectPlayer.PrepareTimeline(_timeline, director);
        }
        director.Play();
        m_playingDirectors.Add(director);
    }

    /// <summary>Scene側の個別設定がなくても通常Effect Timelineを再生できる構成を補完します。</summary>
    private void EnsureTimelinePlaybackComponents()
    {
        // 共通Directorが未設定の場合はEffectSystemと同じObjectへ用意します。
        if (m_effectDirector == null)
        {
            m_effectDirector = GetComponent<PlayableDirector>();

            // 既存Directorがない場合だけ新しいComponentを追加します。
            if (m_effectDirector == null)
            {
                m_effectDirector = gameObject.AddComponent<PlayableDirector>();
            }
        }

        // Camera演出のBinding制御が未設定の場合はScene内または同じObjectから補完します。
        if (m_cameraEffectPlayer == null)
        {
            m_cameraEffectPlayer = FindFirstObjectByType<CameraEffectPlayer>();

            // SceneにCamera演出制御がない場合だけEffectSystemと同じObjectへ追加します。
            if (m_cameraEffectPlayer == null)
            {
                CameraEffectBinding cameraBinding =
                    GetComponent<CameraEffectBinding>(); // Camera Trackへ渡す自動補完可能なBinding。

                // Bindingが未作成の場合だけPlayerより先に追加します。
                if (cameraBinding == null)
                {
                    cameraBinding = gameObject.AddComponent<CameraEffectBinding>();
                }

                m_cameraEffectPlayer = gameObject.AddComponent<CameraEffectPlayer>();
            }
        }
    }

    /// <summary>
    /// 登録されたパーティクル群を再生します。
    /// </summary>
    private void PlayParticles(
        ParticleSystem[] _particles,
        float _intensityMultiplier)
    {
        // 再生を切り替えるパーティクルの一覧が未設定の状態で参照しないようにします。
        if (_particles == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        foreach (ParticleSystem particle in _particles)
        {
            // 再生を切り替えるパーティクルが未設定の状態で参照しないようにします。
            if (particle == null)
            {
                // 未設定の項目を飛ばして、残りの項目を処理します。
                continue;
            }

            ParticleSystem.EmissionModule emission = particle.emission;
            if (!m_particleRateOverTimeBaselines.TryGetValue(particle, out float timeBaseline))
            {
                timeBaseline = emission.rateOverTimeMultiplier;
                m_particleRateOverTimeBaselines.Add(particle, timeBaseline);
            }
            if (!m_particleRateOverDistanceBaselines.TryGetValue(particle, out float distanceBaseline))
            {
                distanceBaseline = emission.rateOverDistanceMultiplier;
                m_particleRateOverDistanceBaselines.Add(particle, distanceBaseline);
            }
            emission.rateOverTimeMultiplier = timeBaseline * _intensityMultiplier;
            emission.rateOverDistanceMultiplier = distanceBaseline * _intensityMultiplier;

            particle.Play();
        }
    }

    /// <summary>登録されたVFX Graphを初期状態から再生します。</summary>
    private static void PlayVisualEffects(VisualEffect[] _visualEffects)
    {
        // 再生を切り替えるVFX Graphの一覧が未設定の状態で参照しないようにします。
        if (_visualEffects == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        for (int i = 0; i < _visualEffects.Length; ++i)
        {
            VisualEffect visualEffect = _visualEffects[i]; //今回再生するVFX Graph。

            // 未設定のVFX欄を再生対象から除外します。
            if (visualEffect == null)
            {
                // 未設定の項目を飛ばして、残りの項目を処理します。
                continue;
            }

            visualEffect.Reinit();
            visualEffect.Play();
        }
    }

    /// <summary>
    /// 登録された音声群を再生します。
    /// </summary>
    private void PlayAudioSources(
        AudioSource[] _audiosources,
        float _intensityMultiplier)
    {
        if (_audiosources == null)
        {
            return;
        }

        foreach (AudioSource audioSource in _audiosources)
        {
            // 音を出力する再生先が未設定の状態で参照しないようにします。
            if (audioSource == null)
            {
                // 未設定の項目を飛ばして、残りの項目を処理します。
                continue;
            }

            if (!m_audioVolumeBaselines.TryGetValue(audioSource, out float volumeBaseline))
            {
                volumeBaseline = audioSource.volume;
                m_audioVolumeBaselines.Add(audioSource, volumeBaseline);
            }
            audioSource.volume = Mathf.Clamp01(volumeBaseline * _intensityMultiplier);

            audioSource.Play();
        }
    }

    /// <summary>
    /// 登録されたライト制御群を開始します。
    /// </summary>
    private static void PlayLights(
        LightController[] _lightcontrollers,
        float _intensityMultiplier)
    {
        if (_lightcontrollers == null)
        {
            return;
        }

        foreach (LightController lightController in _lightcontrollers)
        {
            // 照明の変化を実行する制御先が未設定の状態で参照しないようにします。
            if (lightController == null)
            {
                // 未設定の項目を飛ばして、残りの項目を処理します。
                continue;
            }

            lightController.Illumination(_intensityMultiplier);
        }
    }

    /// <summary>
    /// パーティクル、音声、Timelineのいずれかが再生中か確認します。
    /// </summary>
    private bool HasPlayingEffect(SEffectData _effects)
    {
        if (_effects.Timeline != null)
        {
            PlayableDirector director = m_effectDirector; // Timelineの再生先。
            if (_effects.Director != null)
            {
                director = _effects.Director;
            }
            if (director != null && director.state == PlayState.Playing)
            {
                return true;
            }
        }

        if (_effects.Particles != null)
        {
            foreach (ParticleSystem particle in _effects.Particles)
            {
                if (particle != null && particle.isPlaying)
                {
                    return true;
                }
            }
        }

        if (_effects.AudioSources != null)
        {
            foreach (AudioSource audioSource in _effects.AudioSources)
            {
                if (audioSource != null && audioSource.isPlaying)
                {
                    return true;
                }
            }
        }

        if (_effects.VisualEffects != null)
        {
            foreach (VisualEffect visualEffect in _effects.VisualEffects)
            {
                if (visualEffect != null
                    && visualEffect.aliveParticleCount > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Effect設定に応じて画面全体のストロボを開始します。</summary>
    private void PlayStrobe(
        SEffectData _effects,
        float _intensityMultiplier)
    {
        if (!_effects.UsesStrobe)
        {
            return;
        }

        EnsureStrobeImage();
        if (m_strobeImage == null)
        {
            return;
        }
        if (m_strobeCoroutine != null)
        {
            StopCoroutine(m_strobeCoroutine);
        }
        m_strobeCoroutine = StartCoroutine(
            StrobeRoutine(_effects, _intensityMultiplier));
    }

    private void EnsureStrobeImage()
    {
        if (m_strobeImage != null)
        {
            return;
        }

        GameObject canvasObject = new GameObject(
            "Effect Strobe Canvas",
            typeof(RectTransform),
            typeof(Canvas));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>(); // 画面上の演出を表示するCanvas。
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue - 10;

        GameObject imageObject = new GameObject(
            "Effect Strobe",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        imageObject.transform.SetParent(canvasObject.transform, false);
        RectTransform imageRect = imageObject.GetComponent<RectTransform>();
        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;
        m_strobeImage = imageObject.GetComponent<Image>();
        m_strobeImage.raycastTarget = false;
        m_strobeImage.color = Color.clear;
    }

    private IEnumerator StrobeRoutine(
        SEffectData _effects,
        float _intensityMultiplier)
    {
        float elapsed = 0.0f;
        Color color = _effects.StrobeColor;
        while (elapsed < _effects.StrobeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / _effects.StrobeDuration);
            float pulse = Mathf.Abs(Mathf.Sin(
                progress * _effects.StrobeFlashCount * Mathf.PI));
            color.a = pulse
                * (1.0f - progress)
                * Mathf.Clamp01(_effects.StrobeMaximumAlpha * _intensityMultiplier);
            m_strobeImage.color = color;
            yield return null;
        }

        m_strobeImage.color = Color.clear;
        m_strobeCoroutine = null;
    }

    /// <summary>Effect設定に応じて現在のカメラへ加算式の揺れを開始します。</summary>
    private void PlayCameraShake(
        SEffectData _effects,
        float _intensityMultiplier)
    {
        if (!_effects.UsesCameraShake || _effects.CameraShakeStrength <= 0.0f)
        {
            return;
        }

        if (m_cameraShakeCoroutine != null)
        {
            StopCoroutine(m_cameraShakeCoroutine);
        }
        CinemachineCore.CameraUpdatedEvent.RemoveListener(
            ApplyCinemachineCameraShake);
        RestoreCinemachineCameraShake();
        Camera.onPreCull -= ApplyCameraProjectionShake;
        Camera.onPostRender -= RestoreCameraProjection;
        RestoreCameraProjection();
        m_cameraShakeCoroutine = StartCoroutine(
            CameraShakeRoutine(_effects, _intensityMultiplier));
    }

    private IEnumerator CameraShakeRoutine(
        SEffectData _effects,
        float _intensityMultiplier)
    {
        m_activeShakeCamera = m_cameraShakeTarget;
        if (m_activeShakeCamera == null)
        {
            m_activeShakeCamera = Camera.main;
        }
        if (m_activeShakeCamera == null)
        {
            m_activeShakeCamera = FindFirstObjectByType<Camera>();
        }
        if (m_activeShakeCamera == null)
        {
            m_cameraShakeCoroutine = null;
            yield break;
        }

        m_activeShakeBrain = m_activeShakeCamera.GetComponent<CinemachineBrain>();
        if (m_activeShakeBrain != null)
        {
            CinemachineCore.CameraUpdatedEvent.AddListener(
                ApplyCinemachineCameraShake);
        }
        else
        {
            Camera.onPreCull += ApplyCameraProjectionShake;
            Camera.onPostRender += RestoreCameraProjection;
        }
        float elapsed = 0.0f;
        float seed = Random.Range(0.0f, 1000.0f);
        while (elapsed < _effects.CameraShakeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / _effects.CameraShakeDuration);
            float amplitude = _effects.CameraShakeStrength
                * _intensityMultiplier
                * (1.0f - progress);
            float sampleTime = seed + elapsed * _effects.CameraShakeFrequency;
            m_cameraProjectionOffset = new Vector2(
                Mathf.PerlinNoise(sampleTime, 0.0f) * 2.0f - 1.0f,
                Mathf.PerlinNoise(0.0f, sampleTime) * 2.0f - 1.0f)
                * amplitude;
            yield return null;
        }

        CinemachineCore.CameraUpdatedEvent.RemoveListener(
            ApplyCinemachineCameraShake);
        RestoreCinemachineCameraShake();
        Camera.onPreCull -= ApplyCameraProjectionShake;
        Camera.onPostRender -= RestoreCameraProjection;
        RestoreCameraProjection();
        m_activeShakeBrain = null;
        m_activeShakeCamera = null;
        m_cameraProjectionOffset = Vector2.zero;
        m_cameraShakeCoroutine = null;
    }

    /// <summary>
    /// Camera Effect Timelineを反映した最終出力Cameraへ揺れを加算します。
    /// </summary>
    private void ApplyCinemachineCameraShake(CinemachineBrain _brain)
    {
        if (_brain == null
            || _brain != m_activeShakeBrain
            || m_activeShakeCamera == null)
        {
            return;
        }

        RestoreCinemachineCameraShake();
        const float positionScale = 10.0f; //従来の画面比率StrengthをWorld移動量へ変換
        Transform cameraTransform = m_activeShakeCamera.transform;
        m_appliedCinemachineShakeOffset =
            (cameraTransform.right * m_cameraProjectionOffset.x
                + cameraTransform.up * m_cameraProjectionOffset.y)
            * positionScale;
        cameraTransform.position += m_appliedCinemachineShakeOffset;
    }

    private void RestoreCinemachineCameraShake()
    {
        if (m_activeShakeCamera == null
            || m_appliedCinemachineShakeOffset == Vector3.zero)
        {
            return;
        }

        m_activeShakeCamera.transform.position -=
            m_appliedCinemachineShakeOffset;
        m_appliedCinemachineShakeOffset = Vector3.zero;
    }

    private void ApplyCameraProjectionShake(Camera _camera)
    {
        if (_camera == null || _camera != m_activeShakeCamera)
        {
            return;
        }

        m_originalProjectionMatrix = _camera.projectionMatrix;
        Matrix4x4 shakenProjection = m_originalProjectionMatrix;
        shakenProjection.m02 += m_cameraProjectionOffset.x;
        shakenProjection.m12 += m_cameraProjectionOffset.y;
        _camera.projectionMatrix = shakenProjection;
        b_m_projectionOffsetApplied = true;
    }

    private void RestoreCameraProjection(Camera _camera)
    {
        if (_camera == null || _camera != m_activeShakeCamera)
        {
            return;
        }
        RestoreCameraProjection();
    }

    private void RestoreCameraProjection()
    {
        if (!b_m_projectionOffsetApplied || m_activeShakeCamera == null)
        {
            return;
        }

        m_activeShakeCamera.projectionMatrix = m_originalProjectionMatrix;
        b_m_projectionOffsetApplied = false;
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(
            ApplyCinemachineCameraShake);
        RestoreCinemachineCameraShake();
        Camera.onPreCull -= ApplyCameraProjectionShake;
        Camera.onPostRender -= RestoreCameraProjection;
        RestoreCameraProjection();
        if (m_strobeImage != null)
        {
            m_strobeImage.color = Color.clear;
        }
    }
}
