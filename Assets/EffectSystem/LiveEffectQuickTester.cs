/*━━━━━━━━━*
*@file LiveEffectQuickTester.cs*
*@brief 展開用ライブエフェクトをすぐ再生確認する簡易UI*
*@author 24cu0312 久場洸太*
*@date 2026/07/28*
*最終更新日 2026/07/28*
*@remarks 開発確認用*
*━━━━━━━━━*/

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 追加CanvasなしでEffectSystemの登録演出を切り替えて確認します。
/// </summary>
public sealed class LiveEffectQuickTester : MonoBehaviour
{
    private const float EPlaybackButtonHeight = 34.0f; // 再生・停止ボタンの高さ。
    private const float EEffectListSpacing = 4.0f; // 再生操作と演出一覧の間隔。
    private const float EEffectRowButtonHeight = 28.0f; // 演出一覧で選択する行ボタンの高さ。

    private const int EFirstEffectIndex = 0; //先頭演出番号
    private const float EPanelWidth = 360.0f;
    private const float EPanelHeight = 520.0f;
    private const float EPanelMargin = 16.0f;

    [SerializeField] private EffectSystem m_effectSystem; //確認対象

    private readonly List<string> m_effectNames = new List<string>(); //演出名一覧
    private int m_selectedIndex; //選択中演出番号
    private Vector2 m_effectListScrollPosition;
    private Rect m_panelRect;

    /// <summary>
    /// 同じObjectのEffectSystemと登録済み演出名を取得します。
    /// </summary>
    private void Awake()
    {
        LiveStagePostProcess.GetOrCreate(gameObject);
        EffectDebugKeySettings.GetOrCreate(gameObject);

        if (m_effectSystem == null)
        {
            m_effectSystem = GetComponent<EffectSystem>();
        }

        RefreshNames();
        LogSelection();
        m_panelRect = new Rect(
            EPanelMargin,
            EPanelMargin,
            EPanelWidth,
            Mathf.Min(EPanelHeight, Screen.height - EPanelMargin * 2.0f));
    }

    /// <summary>選択、再生、停止を行うスクロール対応の確認Panelを表示します。</summary>
    private void OnGUI()
    {
        float maximumHeight = Mathf.Max(240.0f, Screen.height - EPanelMargin * 2.0f);
        m_panelRect.width = Mathf.Min(EPanelWidth, Screen.width - EPanelMargin * 2.0f);
        m_panelRect.height = Mathf.Min(EPanelHeight, maximumHeight);
        m_panelRect.x = Mathf.Clamp(
            m_panelRect.x,
            0.0f,
            Mathf.Max(0.0f, Screen.width - m_panelRect.width));
        m_panelRect.y = Mathf.Clamp(
            m_panelRect.y,
            0.0f,
            Mathf.Max(0.0f, Screen.height - m_panelRect.height));
        m_panelRect = GUI.Window(
            GetInstanceID(),
            m_panelRect,
            DrawEffectPanel,
            "Effect Debug");
    }

    private void DrawEffectPanel(int _windowId)
    {
        GUILayout.Label(
            m_effectNames.Count == 0
                ? "Effectが登録されていません"
                : $"選択中: {m_effectNames[m_selectedIndex]}");

        GUILayout.BeginHorizontal();
        GUI.enabled = m_effectNames.Count > 0;
        if (GUILayout.Button("再生", GUILayout.Height(EPlaybackButtonHeight)))
        {
            PlaySelectedEffect();
        }
        GUI.enabled = m_effectSystem != null;
        if (GUILayout.Button("すべて停止", GUILayout.Height(EPlaybackButtonHeight)))
        {
            m_effectSystem.StopAllEffects();
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.Space(EEffectListSpacing);
        GUILayout.Label("Effect List");
        m_effectListScrollPosition = GUILayout.BeginScrollView(
            m_effectListScrollPosition,
            GUI.skin.box);
        for (int i = 0; i < m_effectNames.Count; ++i)
        {
            Color previousColor = GUI.backgroundColor; // 選択表示の描画後に復元する色。
            if (i == m_selectedIndex)
            {
                GUI.backgroundColor = new Color(0.25f,
                    0.75f,
                    1.0f);
            }
            if (GUILayout.Button(m_effectNames[i], GUILayout.Height(EEffectRowButtonHeight)))
            {
                m_selectedIndex = i;
                LogSelection();
            }
            GUI.backgroundColor = previousColor;
        }
        GUILayout.EndScrollView();

        GUI.DragWindow(new Rect(0.0f,
            0.0f,
            m_panelRect.width,
            24.0f));
    }

    [ContextMenu("Play Selected Effect")]
    public void PlaySelectedEffect()
    {
        if (m_effectSystem == null || m_effectNames.Count == 0)
        {
            return;
        }

        string effectName = m_effectNames[m_selectedIndex]; // 一覧から再生対象を特定する演出名。
        m_effectSystem.StopAllEffects();
        m_effectSystem.PlayMusicNodeEffects(effectName);
        Debug.Log($"Effect確認: {effectName} を再生しました。", this);
    }

    private void LogSelection()
    {
        if (m_effectNames.Count == 0)
        {
            Debug.LogWarning("Effect確認: 登録されたEffectがありません。", this);
            return;
        }

        Debug.Log(
            $"Effect確認 [{m_selectedIndex + 1}/{m_effectNames.Count}]: "
            + $"{m_effectNames[m_selectedIndex]}  "
            + "(画面パネルから選択)",
            this);
    }

    /// <summary>
    /// EffectSystemから名前付きEffectDataを収集します。
    /// </summary>
    private void RefreshNames()
    {
        m_effectNames.Clear();
        m_selectedIndex = EFirstEffectIndex;
        // 演出の再生と停止を行う制御先が未設定の状態で参照しないようにします。
        if (m_effectSystem == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        SEffectData[] effectDatas = m_effectSystem.GetEffectDatas(); //登録済み演出
        // 再生対象を絞り込む演出設定の一覧が未設定の状態で参照しないようにします。
        if (effectDatas == null)
        {
            // 参照が解決されるまで、この処理を見送ります。
            return;
        }

        for (int i = 0; i < effectDatas.Length; ++i)
        {
            if (string.IsNullOrWhiteSpace(effectDatas[i].EffectName))
            {
                continue;
            }

            m_effectNames.Add(effectDatas[i].EffectName);
        }
    }
}
