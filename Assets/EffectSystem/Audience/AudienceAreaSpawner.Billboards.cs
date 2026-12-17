// 24cu0312 久場洸太
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AudienceAreaSpawner
{
    private const string EBillboardShaderPath = "RearAudienceBillboard"; // ビルドに含める後方観客用シェーダー。
    private const int EImageSize = 64; // 共有シルエット画像の解像度。
    private const float EDefaultCaptureCardSize = 3.2f; // モデル寸法を取得できない場合の撮影カードの一辺。
    private static readonly Vector2 EStaticCardSize = new Vector2(0.85f, 1.75f); // 静止画の表示寸法。

    [Header("Audience Mesh And Billboards")]
    [SerializeField, Range(0.0f, 1.0f)]
    [Tooltip("生成できた観客のうち、ステージに近い席を実メッシュにする割合です。")]
    private float m_frontAudienceFraction = 0.25f; // ステージに近い席で実メッシュを残す割合。

    [SerializeField, Min(0)]
    [Tooltip("手前に生成する実メッシュの最低人数です。割合から求めた人数がこれより多い場合は、そちらを使います。")]
    private int m_minimumFrontMeshCount; // 割合が低い設定でもステージ側に確保する実メッシュ席数。
    [SerializeField]
    private Texture2D m_rearAudienceImage; // 後方席で共有する透過画像。未設定時はシルエット。

    private readonly List<Vector3> m_rearSeatPositions = new List<Vector3>(); // 後方席のワールド座標。
    private float m_frontSeatDistance = float.PositiveInfinity; // 3D観客を残す水平距離の二乗。
    private Material m_rearAudienceMaterial; // 全後方席で共有する描画素材。
    private Texture2D m_generatedAudienceImage; // 未設定時だけ生成する共有画像。
    private Mesh m_rearAudienceMesh; // 後方席を一括描画する生成メッシュ。
    private RearAudienceCapture m_rearAudienceCapture; // リアクションを同期する撮影先。

    private void PrepareRearSeats(
        List<Vector3> _positions, // 床と除外範囲を確認済みの席候補。
        int _spawnCount) // 候補から実際に生成する観客数。
    {
        m_frontSeatDistance = float.PositiveInfinity;

        // ステージの基準点がある客席だけ、近い席を優先して3D表示にします。
        if (m_facingTarget == null || _spawnCount == 0 || m_frontAudienceFraction >= 1.0f)
        {
            return;
        }

        // シェーダーが利用できる場合に限り後方席を振り分けます。
        if (m_rearAudienceMaterial == null)
        {
            Shader shader = Resources.Load<Shader>(EBillboardShaderPath); // 後方席の透過切り抜きシェーダー。
            if (shader == null)
            {
                return;
            }

            m_rearAudienceMaterial = new Material(shader);
        }

        m_rearAudienceMaterial.mainTexture = m_rearAudienceImage != null
            ? m_rearAudienceImage
            : GetDefaultAudienceImage();
        var distances = new List<float>(_spawnCount); // 生成対象の席だけを基準に実メッシュ席の境界を求める距離一覧。
        for (int i = 0; i < _spawnCount; ++i)
        {
            int candidateIndex = Mathf.FloorToInt((float)i * _positions.Count / _spawnCount); // 生成時と同じ等間隔の候補番号。
            distances.Add(GetSeatDistance(_positions[candidateIndex]));
        }

        distances.Sort();
        int countByFraction = Mathf.CeilToInt(_spawnCount * Mathf.Clamp01(m_frontAudienceFraction)); // 割合から求めた実メッシュ席数。
        int frontCount = Mathf.Clamp(Mathf.Max(countByFraction, m_minimumFrontMeshCount), 0, _spawnCount); // 確保できた席数の範囲内で採用する実メッシュ席数。
        m_frontSeatDistance = frontCount > 0 ? distances[frontCount - 1] : -1.0f;
    }

    private float GetSeatDistance(Vector3 _localPosition)
    {
        Vector3 delta = transform.TransformPoint(_localPosition) - m_facingTarget.position; // 席とステージ基準点の差。
        delta.y = 0.0f;
        return delta.sqrMagnitude;
    }

    private bool IsRearSeat(Vector3 _localPosition) // 生成範囲内での座席の位置。
    {
        return m_facingTarget != null && GetSeatDistance(_localPosition) > m_frontSeatDistance;
    }

    private bool TryAddRearSeat(Vector3 _localPosition)
    {
        // 前方席または軽量表示が未設定の場合は既存の生成処理へ渡します。
        if (!IsRearSeat(_localPosition))
        {
            return false;
        }

        m_rearSeatPositions.Add(transform.TransformPoint(_localPosition));
        return true;
    }

    private void RenderRearSeats()
    {
        ReleaseRearAsset(m_rearAudienceMesh);
        m_rearAudienceMesh = null;

        // 後方席がある場合だけ、全席を一つのメッシュにまとめます。
        if (m_rearSeatPositions.Count == 0)
        {
            return;
        }

        var batch = new GameObject("Rear Audience Billboards"); // 後方観客を一括描画するオブジェクト。
        batch.layer = gameObject.layer;
        batch.transform.SetParent(transform, false);
        var renderer = batch.AddComponent<MeshRenderer>(); // 後方席の共有描画設定。
        renderer.sharedMaterial = m_rearAudienceMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var vertices = new List<Vector3>(); // 座席カードの中心座標。
        var uv = new List<Vector2>(); // 共有画像をカードに貼る座標。
        var pattern = new List<Vector2>(); // 各カードが表示する撮影パターン番号。
        var triangles = new List<int>(); // 座席カードを構成する三角形。
        int patternCount = 1; // 静止画または撮影アトラスの表示パターン数。

        // ゲーム中は既存観客を客席外で撮影し、その映像を共有します。
        if (Application.isPlaying && m_audiencePrefab != null)
        {
            var captureObject = new GameObject("Rear Audience Capture - Below Stage"); // 客席の破棄に合わせて撮影も終了する親。
            captureObject.transform.SetParent(batch.transform, false);
            m_rearAudienceCapture = captureObject.AddComponent<RearAudienceCapture>();
            m_rearAudienceMaterial.mainTexture = m_rearAudienceCapture.Initialize(
                m_audiencePrefab,
                m_facingTarget != null ? m_facingTarget.position : transform.position,
                ConfigureRearCaptureModel);
            patternCount = RearAudienceCapture.PatternCount;
        }

        m_rearAudienceMaterial.SetFloat("_PatternCount", patternCount);
        m_rearAudienceMaterial.SetFloat("_UseCaptureKey", patternCount > 1 ? 1.0f : 0.0f);
        Vector2 cardSize = EStaticCardSize; // 後方席に表示するカードのワールド寸法。
        // 撮影時は前方観客の標準倍率を使い、余白を除いた人物部分を元モデルに合わせます。
        if (m_rearAudienceCapture != null)
        {
            float originalSize = m_rearAudienceCapture.OriginalCardSize; // 元モデルの実寸から換算した撮影カードの一辺。
            float typicalScale = (m_scaleRange.x + m_scaleRange.y) * 0.5f; // 前方席で適用するランダム倍率の中央値。
            cardSize = Vector2.one * (originalSize > 0.0f
                ? originalSize * typicalScale
                : EDefaultCaptureCardSize);
        }
        foreach (Vector3 position in m_rearSeatPositions)
        {
            int start = vertices.Count; // 今回追加するカードの先頭頂点番号。
            Vector3 center = batch.transform.InverseTransformPoint(
                position + Vector3.up * (cardSize.y * 0.5f + m_groundOffset)); // 足元を床に合わせる中心。
            for (int i = 0; i < 4; ++i)
            {
                vertices.Add(center);
                uv.Add(new Vector2(i % 2, i / 2));
                pattern.Add(new Vector2((start / 4) % patternCount, 0.0f));
            }

            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start + 3);
        }

        m_rearAudienceMaterial.SetVector("_CardSize", new Vector4(cardSize.x, cardSize.y, 0, 0));
        m_rearAudienceMesh = new Mesh { name = "Rear Audience Cards" };
        m_rearAudienceMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m_rearAudienceMesh.SetVertices(vertices);
        m_rearAudienceMesh.SetUVs(0, uv);
        m_rearAudienceMesh.SetUVs(1, pattern);
        m_rearAudienceMesh.SetTriangles(triangles, 0);
        Bounds bounds = m_rearAudienceMesh.bounds; // カメラ方向へ広げた頂点を含める描画範囲。
        bounds.Expand(batch.transform.InverseTransformVector(Vector3.one * cardSize.magnitude).magnitude * 2.0f);
        m_rearAudienceMesh.bounds = bounds;
        batch.AddComponent<MeshFilter>().sharedMesh = m_rearAudienceMesh;
        Debug.Log($"後方観客ビルボードを生成しました: {m_rearSeatPositions.Count}席、{patternCount}パターン。", batch);
    }

    private const float ERearCapturePenlightSizeMultiplier = 1.35f; // 後方席の縮小映像でペンライトの輪郭を残す倍率。

    private AudienceReaction ConfigureRearCaptureModel(GameObject _seat, GameObject _model)
    {
        AudienceReaction reaction = _seat.AddComponent<AudienceReaction>(); // 撮影枠を基準にジャンプや揺れを加える制御。
        reaction.ConfigureAnimation(
            m_proceduralReactionStrengthMultiplier,
            m_reactionAnimationWeight,
            m_reactionAnimations);
        reaction.CaptureCurrentTransform();

        // 前方と同じ発光設定を使い、撮影用の寸法補正を適用します。
        if (b_m_enablePenlights)
        {
            AudiencePenlight penlight = _model.GetComponent<AudiencePenlight>(); // ボルテージに反応する撮影用ペンライト。
            if (penlight == null)
            {
                penlight = _model.AddComponent<AudiencePenlight>();
            }

            penlight.enabled = true;
            penlight.Initialize(
                m_voltageSystem,
                m_minimumPenlightIntensity,
                m_maximumPenlightIntensity,
                ERearCapturePenlightSizeMultiplier);
        }

        return reaction;
    }

    private void PlayRearCaptureReaction(
        int _pattern,
        EAudienceReaction _reaction,
        float _strength)
    {
        // 撮影構成がある場合だけ、前方席と同じ反応を撮影モデルへ渡します。
        if (m_rearAudienceCapture != null)
        {
            m_rearAudienceCapture.PlayReaction(
                _pattern,
                _reaction,
                _strength);
        }
    }

    private void PlayRearCaptureJudgement(bool _success, float _strength)
    {
        // 撮影用モデルがある場合に、今回の判定に対応する動作を3組で共有します。
        if (m_rearAudienceCapture == null)
        {
            return;
        }

        EAudienceReaction reaction = _success
            ? GetSuccessReaction()
            : EAudienceReaction.Disappointed; // 判定ごとに全組で共有するリアクション。
        for (int i = 0; i < RearAudienceCapture.PatternCount; ++i)
        {
            PlayRearCaptureReaction(
                i,
                reaction,
                _strength);
        }
    }

    private Texture2D GetDefaultAudienceImage()
    {
        // 初回だけ頭・胴体・腕・脚のシルエットを共有画像へ描きます。
        if (m_generatedAudienceImage == null)
        {
            m_generatedAudienceImage = new Texture2D(EImageSize, EImageSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[EImageSize * EImageSize]; // 透過背景と観客シルエットを格納する画素。
            for (int i = 0; i < EImageSize; ++i)
            {
                float height = (float)i / EImageSize; // 頭から足までの描画位置を決める高さ。
                for (int j = 0; j < EImageSize; ++j)
                {
                    float side = Mathf.Abs((float)j / EImageSize - 0.5f); // 体の中心からの横距離。
                    bool head = side * side + Mathf.Pow((height - 0.86f) * 1.8f, 2.0f) < 0.025f; // 頭の輪郭。
                    bool body = height > 0.34f && height < 0.76f && side < 0.26f; // 胴体の輪郭。
                    bool arms = height > 0.39f && height < 0.7f && side < 0.37f; // 腕を含む幅。
                    bool legs = height > 0.04f && height <= 0.34f && side > 0.045f && side < 0.23f; // 左右の脚。
                    pixels[i * EImageSize + j] = head ? new Color32(153, 116, 99, 255)
                        : body || arms ? new Color32(68, 78, 105, 255)
                        : legs ? new Color32(41, 44, 56, 255) : default;
                }
            }

            m_generatedAudienceImage.SetPixels32(pixels);
            m_generatedAudienceImage.Apply(false, true);
        }

        return m_generatedAudienceImage;
    }

    private void OnDestroy()
    {
        ReleaseRearAsset(m_rearAudienceMesh);
        ReleaseRearAsset(m_rearAudienceMaterial);
        ReleaseRearAsset(m_generatedAudienceImage);
    }

    private static void ReleaseRearAsset(Object _asset)
    {
        if (_asset == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(_asset);
        }
        else
        {
            DestroyImmediate(_asset);
        }
    }
}
