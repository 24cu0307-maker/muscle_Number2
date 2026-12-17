// 24cu0312 久場洸太
using UnityEngine;
using System.Collections;

/// <summary>客席外の少数の観客を撮影し、後方席が共有する透過映像を生成します。</summary>
public sealed class RearAudienceCapture : MonoBehaviour
{
    public const int PatternCount = 3; // 一度に撮影する観客パターン数。
    private const float EGroupReactionDelay = 0.18f; // 後方の組ごとに反応をずらす間隔。
    private const int ETilePixels = 384; // 拡大表示でも手元の細い光を記録する一人分の解像度。
    private const float ETileWorldSize = 4.0f; // 挙げた手とペンライトも一枠に収める撮影寸法。
    private const float EModelHeight = 2.5f; // アニメーション用の余白を残したモデル高。
    private const float ECameraDistance = 6.0f; // 撮影用カメラとモデルの距離。
    private const float ECaptureLightRange = 16.0f; // 客席外の撮影モデルを覆う照明距離。
    private const float ECaptureLightAngle = 100.0f; // 横並びのモデル全体を照らす照射角。
    private const float EKeyLightIntensity = 5.0f; // 撮影面の明るさを確保する主照明。
    private const float EFillLightIntensity = 2.0f; // 主照明の反対側の陰を補う照明。
    private static readonly Color EKeyBackground = Color.black; // 加算描画したペンライトの色に背景色が混ざらない撮影背景。
    private const float ECaptureDepthBelowStage = 24.0f; // ステージからすぐ探せる地下の撮影深度。

    private RenderTexture m_captureTexture; // 全パターンを横並びに保存する共有映像。
    private readonly AudienceReaction[] m_reactions = new AudienceReaction[PatternCount]; // 前方の反応を受け取る撮影モデル。
    private readonly Coroutine[] m_pendingReactions = new Coroutine[PatternCount]; // 組ごとの反応予約を置き換えるための参照。
    private readonly Transform[] m_models = new Transform[PatternCount]; // 撮影位置からの移動を抑えるモデルのルート。
    private readonly Vector3[] m_modelScales = new Vector3[PatternCount]; // 撮影枠に合わせたモデルの基準倍率。
    private readonly Quaternion[] m_modelRotations = new Quaternion[PatternCount]; // 撮影向きを保つモデルの基準回転。
    public float OriginalCardSize { get; private set; } // 撮影余白を含め、元モデルの実寸で表示するカードの一辺。

    public RenderTexture Initialize(
        GameObject _prefab,
        Vector3 _stagePosition,
        System.Func<GameObject, GameObject, AudienceReaction> _configureModel)
    {
        transform.position = _stagePosition + Vector3.down * ECaptureDepthBelowStage;
        m_captureTexture = new RenderTexture(ETilePixels * PatternCount, ETilePixels, 24,
            RenderTextureFormat.ARGB32)
        {
            name = "Rear Audience Live Atlas",
            wrapMode = TextureWrapMode.Clamp
        };
        m_captureTexture.Create();

        GameObject cameraObject = new GameObject("Audience Capture Camera"); // 撮影結果を共有テクスチャへ出力するカメラ。
        cameraObject.transform.SetParent(transform, false);
        cameraObject.transform.SetPositionAndRotation(
            transform.position + Vector3.forward * ECameraDistance,
            Quaternion.LookRotation(Vector3.back));
        Camera captureCamera = cameraObject.AddComponent<Camera>(); // 通常画面には出力しない撮影専用カメラ。
        captureCamera.clearFlags = CameraClearFlags.SolidColor;
        captureCamera.backgroundColor = EKeyBackground;
        captureCamera.orthographic = true;
        captureCamera.aspect = PatternCount;
        captureCamera.orthographicSize = ETileWorldSize * 0.5f;
        captureCamera.farClipPlane = ECameraDistance * 2.0f;
        captureCamera.allowHDR = false;
        captureCamera.allowMSAA = false;
        captureCamera.targetTexture = m_captureTexture;
        captureCamera.aspect = PatternCount;
        captureCamera.depth = -100.0f;

        AddCaptureLight(
            "Audience Capture Key",
            new Vector3(-3.5f, 4.0f, 6.0f),
            EKeyLightIntensity);
        AddCaptureLight(
            "Audience Capture Fill",
            new Vector3(4.0f, 2.0f, 5.0f),
            EFillLightIntensity);

        for (int i = 0; i < PatternCount; ++i)
        {
            GameObject model = Instantiate(_prefab, transform); // 通常客席と同じ外見とAnimatorを持つ撮影モデル。
            model.name = $"Capture Audience {i + 1}";
            foreach (MonoBehaviour behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                behaviour.enabled = false;
            }

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }

            foreach (Animator animator in model.GetComponentsInChildren<Animator>())
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.speed = 0.9f + 0.1f * i;
            }

            float originalHeight = FrameModel(model, (PatternCount / 2 - i) * ETileWorldSize); // 撮影倍率を掛ける前のモデル高。
            // 最初に測定できたモデル高で、撮影枠に含まれる余白を換算します。
            if (OriginalCardSize <= 0.0f && originalHeight > 0.0f)
            {
                OriginalCardSize = originalHeight * ETileWorldSize / EModelHeight;
            }

            GameObject seat = new GameObject($"Capture Seat {i + 1}"); // 組番号で識別できる撮影位置の基準。
            seat.transform.SetParent(transform, false);
            seat.transform.position = model.transform.position;
            model.transform.SetParent(seat.transform, true);
            m_models[i] = model.transform;
            m_modelScales[i] = model.transform.localScale;
            m_modelRotations[i] = model.transform.localRotation;
            m_reactions[i] = _configureModel(seat, model);
        }

        return m_captureTexture;
    }

    private void LateUpdate()
    {
        for (int i = 0; i < m_models.Length; ++i)
        {
            Transform model = m_models[i]; // アニメーション評価後に撮影枠へ固定するルート。

            // クリップのルート座標を取り除き、骨のポーズと親のジャンプ動作を残します。
            if (model != null)
            {
                model.SetLocalPositionAndRotation(Vector3.zero, m_modelRotations[i]);
                model.localScale = m_modelScales[i];
            }
        }
    }

    public void PlayReaction(
        int _pattern,
        EAudienceReaction _reaction,
        float _strength)
    {
        // 前方で選ばれた反応を、対応する撮影パターンへ同じ強度で渡します。
        if (_pattern >= 0 && _pattern < m_reactions.Length && m_reactions[_pattern] != null)
        {
            // 次の判定が来たら同じ組の古い予約を取り消します。
            if (m_pendingReactions[_pattern] != null)
            {
                StopCoroutine(m_pendingReactions[_pattern]);
            }

            m_pendingReactions[_pattern] = StartCoroutine(PlayGroupAfterDelay(
                _pattern,
                _reaction,
                _strength));
        }
    }

    private IEnumerator PlayGroupAfterDelay(
        int _pattern,
        EAudienceReaction _reaction,
        float _strength)
    {
        yield return new WaitForSeconds(_pattern * EGroupReactionDelay);
        m_pendingReactions[_pattern] = null;
        m_reactions[_pattern].PlayReaction(_reaction, _strength);
    }

    private void AddCaptureLight(
        string _name,
        Vector3 _position,
        float _intensity)
    {
        GameObject lightObject = new GameObject(_name); // 撮影エリア内だけを照らすライト。
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = _position;
        lightObject.transform.localRotation = Quaternion.LookRotation(-_position);
        Light captureLight = lightObject.AddComponent<Light>(); // 観客モデルの色と輪郭を映す補助照明。
        captureLight.type = LightType.Spot;
        captureLight.range = ECaptureLightRange;
        captureLight.spotAngle = ECaptureLightAngle;
        captureLight.intensity = _intensity;
        captureLight.shadows = LightShadows.None;
    }

    private static float FrameModel(GameObject _model, float _horizontal)
    {
        Renderer[] renderers = _model.GetComponentsInChildren<Renderer>(); // モデルの撮影範囲を計測する対象。
        // メッシュがあるモデルだけを枠内へ配置します。
        if (renderers.Length == 0)
        {
            return 0.0f;
        }

        Bounds bounds = renderers[0].bounds; // モデル全体の描画範囲。
        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }

        float scale = EModelHeight / Mathf.Max(bounds.size.y, 0.01f); // 撮影枠に全身を収める倍率。
        Vector3 centerOffset = bounds.center - _model.transform.position; // モデル原点から描画中心への差。
        _model.transform.localScale *= scale;
        _model.transform.position = _model.transform.parent.position
            + Vector3.right * _horizontal
            - centerOffset * scale + Vector3.down * ((ETileWorldSize - EModelHeight) * 0.5f);
        return bounds.size.y;
    }

    private void OnDestroy()
    {
        // 客席の再生成やシーン終了時に撮影用テクスチャを解放します。
        if (m_captureTexture != null)
        {
            m_captureTexture.Release();
            Destroy(m_captureTexture);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Color oldColor = Gizmos.color; // 他のシーンガイドに影響させないための退避色。
        Color[] groupColors = { Color.cyan, Color.yellow, Color.green }; // 撮影する3組を見分ける色。
        for (int i = 0; i < PatternCount; ++i)
        {
            Vector3 center = transform.position + Vector3.right
                * ((PatternCount / 2 - i) * ETileWorldSize); // 共有映像内の各撮影枠の中心。
            Gizmos.color = groupColors[i];
            Gizmos.DrawWireCube(center, Vector3.one * ETileWorldSize);
            UnityEditor.Handles.Label(
                center + Vector3.up * (ETileWorldSize * 0.5f),
                $"Capture Group {i + 1}");
        }

        Gizmos.color = oldColor;
    }
#endif
}
