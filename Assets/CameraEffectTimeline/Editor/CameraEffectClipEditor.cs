/*━━━━━━━━━
@file        CameraEffectClipEditor.cs
@brief       現在のTimeline時刻へカメラ演出値のキーを登録するEditor UI
@author      24cu0312 久場洸太
@date 作成日 2026/12/01
最終更新日   2026/12/01
@remarks     InspectorボタンとSキーのどちらからでも全項目を保存できる
━━━━━━━━━*/
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Timeline;

namespace CameraEffectTimeline.Editor
{
    /// <summary>CameraEffectClipの設定欄へキー登録ボタンを追加します。</summary>
    [CustomEditor(typeof(CameraEffectClip))]
    public sealed class CameraEffectClipEditor : UnityEditor.Editor
    {
        private const string E_SET_KEY_BUTTON_LABEL =
            "現在時刻へ全項目のキーを登録 (S)"; // 制作者が迷わず使用できるキー登録ボタン名。

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Timelineの再生ヘッドを保存したい時刻へ移動し、このボタンまたはSキーで現在の値を登録します。",
                MessageType.Info);

            // Inspectorのボタンからキー登録が要求されたか確認する。
            if (GUILayout.Button(E_SET_KEY_BUTTON_LABEL, GUILayout.Height(32.0f)))
            {
                // 選択中クリップへ現在の編集値を保存する。
                CameraEffectKeyframeUtility.SetKeyAtCurrentTime(true);
            }
        }
    }

    /// <summary>Timelineの現在時刻へカメラ演出パラメーターを保存します。</summary>
    public static class CameraEffectKeyframeUtility
    {
        private const string E_SHORTCUT_ID = "Camera Effect/Set Key At Current Time"; // Shortcut Managerへ表示する操作名。
        private const string E_CURVES_ASSET_NAME = "Camera Effect Curves"; // Timeline内へ保存するAnimationClip名。
        private const string E_TEMPLATE_PROPERTY_PREFIX = "m_template."; // Clip内のBehaviourへ到達するSerializedProperty接頭辞。
        private const float E_KEY_TIME_TOLERANCE = 0.0001f; // 同一時刻のキーを上書きする判定許容値。

        private static readonly string[] E_ANIMATED_PROPERTY_PATHS =
        {
            E_TEMPLATE_PROPERTY_PREFIX + "orbitYaw",
            E_TEMPLATE_PROPERTY_PREFIX + "orbitPitch",
            E_TEMPLATE_PROPERTY_PREFIX + "orbitDistance",
            E_TEMPLATE_PROPERTY_PREFIX + "cameraLocalPosition.x",
            E_TEMPLATE_PROPERTY_PREFIX + "cameraLocalPosition.y",
            E_TEMPLATE_PROPERTY_PREFIX + "cameraLocalPosition.z",
            E_TEMPLATE_PROPERTY_PREFIX + "cameraLocalEulerAngles.x",
            E_TEMPLATE_PROPERTY_PREFIX + "cameraLocalEulerAngles.y",
            E_TEMPLATE_PROPERTY_PREFIX + "cameraLocalEulerAngles.z",
            E_TEMPLATE_PROPERTY_PREFIX + "fieldOfView",
            E_TEMPLATE_PROPERTY_PREFIX + "dollyDistance"
        }; // 一度の操作で現在値を保存する全カメラパラメーター。

        [Shortcut(E_SHORTCUT_ID, KeyCode.S)]
        private static void SetKeyShortcut()
        {
            SetKeyAtCurrentTime(false);
        }

        [MenuItem("Tools/Camera Effect/Set Key At Current Time")]
        private static void SetKeyMenu()
        {
            SetKeyAtCurrentTime(true);
        }

        /// <summary>選択中クリップの全パラメーターへ現在時刻のキーを登録します。</summary>
        public static bool SetKeyAtCurrentTime(bool _showDialogOnFailure)
        {
            TimelineClip selectedClip = TimelineEditor.selectedClip; // Timelineで現在選択されているクリップ。

            // カメラ演出クリップが選択されているか確認する。
            if (selectedClip == null || !(selectedClip.asset is CameraEffectClip))
            {
                // 対象を選ぶ必要があることを制作者へ知らせる。
                ReportFailure(
                    "Camera Effectのクリップを選択してからキーを登録してください。",
                    _showDialogOnFailure);
                return false;
            }

            UnityEngine.Playables.PlayableDirector director =
                TimelineEditor.inspectedDirector; // Timelineの再生ヘッド時刻を持つDirector。

            // Scene上のPlayableDirectorを表示中か確認する。
            if (director == null)
            {
                // Timelineアセット単体表示では現在時刻を確定できないため登録を中止する。
                ReportFailure(
                    "HierarchyのCamera Effect Systemを選択してTimelineを表示してください。",
                    _showDialogOnFailure);
                return false;
            }

            double sequenceTime = director.time; // Timeline上の現在の再生ヘッド時刻。

            // 再生ヘッドが選択クリップの範囲内か確認する。
            if (sequenceTime < selectedClip.start || sequenceTime > selectedClip.end)
            {
                // 別クリップへ誤ってキーを作らないよう登録を中止する。
                ReportFailure(
                    "再生ヘッドを選択したクリップの範囲内へ移動してください。",
                    _showDialogOnFailure);
                return false;
            }

            float localTime = (float)selectedClip.ToLocalTime(sequenceTime); // Clip Curvesへ保存するクリップ内時刻。
            CameraEffectClip clipAsset = (CameraEffectClip)selectedClip.asset; // 現在値を読み取るPlayableAsset。
            SerializedObject serializedClip = new SerializedObject(clipAsset); // Behaviourの編集値を取得するSerializedObject。
            serializedClip.UpdateIfRequiredOrScript();

            // 初回登録でCurves用AnimationClipが未作成か確認する。
            if (selectedClip.curves == null)
            {
                // Timelineアセット内へキー保存用AnimationClipを作成する。
                selectedClip.CreateCurves(E_CURVES_ASSET_NAME);
            }

            AnimationClip curves = selectedClip.curves; // 選択クリップに保存されるカーブアセット。
            Undo.RegisterCompleteObjectUndo(curves, "Set Camera Effect Key");
            Undo.RegisterCompleteObjectUndo(clipAsset, "Set Camera Effect Key");

            List<string> missingPropertiesList = new List<string>(); // 登録できなかったSerializedPropertyの一覧。

            for (int i = 0; i < E_ANIMATED_PROPERTY_PATHS.Length; i++)
            {
                string propertyPath = E_ANIMATED_PROPERTY_PATHS[i]; // 今回キー登録するプロパティパス。
                SerializedProperty property = serializedClip.FindProperty(propertyPath); // Inspectorで編集された現在値。

                // 指定したプロパティがClip内に存在するか確認する。
                if (property == null)
                {
                    // 実装変更を検出できるよう未登録一覧へ記録する。
                    missingPropertiesList.Add(propertyPath);
                    continue;
                }

                AddOrReplaceKey(
                    curves,
                    clipAsset,
                    propertyPath,
                    property.floatValue,
                    localTime);
            }

            EditorUtility.SetDirty(curves);
            EditorUtility.SetDirty(clipAsset);
            EditorUtility.SetDirty(selectedClip.GetParentTrack().timelineAsset);
            AssetDatabase.SaveAssets();
            TimelineEditor.Refresh(RefreshReason.ContentsModified);

            // 全パラメーターを正常に登録できたか確認する。
            if (missingPropertiesList.Count > 0)
            {
                // 不足したプロパティをConsoleへ具体的に出力する。
                Debug.LogWarning(
                    "Camera Effectの一部プロパティへキーを登録できませんでした: "
                    + string.Join(", ", missingPropertiesList));
                return false;
            }

            Debug.Log(
                $"Camera Effect key saved: {selectedClip.displayName}, "
                + $"Timeline {sequenceTime:F3}s / Clip {localTime:F3}s");
            return true;
        }

        /// <summary>指定プロパティの同時刻キーを追加または上書きします。</summary>
        private static void AddOrReplaceKey(
            AnimationClip _curves,
            CameraEffectClip _clipAsset,
            string _propertyPath,
            float _value,
            float _localTime)
        {
            string animationPropertyName =
                _propertyPath.StartsWith(E_TEMPLATE_PROPERTY_PREFIX)
                ? _propertyPath.Substring(E_TEMPLATE_PROPERTY_PREFIX.Length)
                : _propertyPath; // TimelineがBehaviourへ適用するときに使用する接頭辞なしのBinding名。
            EditorCurveBinding binding = new EditorCurveBinding
            {
                path = string.Empty,
                type = _clipAsset.GetType(),
                propertyName = animationPropertyName
            }; // PlayableAssetの対象フィールドへ接続するCurve Binding。
            AnimationCurve curve =
                AnimationUtility.GetEditorCurve(_curves, binding) ?? new AnimationCurve(); // 既存キーを維持する対象カーブ。
            int existingKeyIndex = FindKeyIndex(curve, _localTime); // 同じ時刻に存在する上書き対象キー番号。

            // 現在時刻に既存キーがあるか確認する。
            if (existingKeyIndex >= 0)
            {
                // キーの時刻を維持し、Inspectorの現在値で上書きする。
                Keyframe updatedKey = curve.keys[existingKeyIndex]; // 接線設定を維持する既存キー。
                updatedKey.value = _value;
                curve.MoveKey(existingKeyIndex, updatedKey);
            }
            else
            {
                // 新しい時刻へInspectorの現在値を登録する。
                curve.AddKey(new Keyframe(_localTime, _value));
            }

            AnimationUtility.SetEditorCurve(_curves, binding, curve);
        }

        /// <summary>指定時刻と同一とみなせるキー番号を返します。</summary>
        private static int FindKeyIndex(
            AnimationCurve _curve,
            float _localTime)
        {
            Keyframe[] keys = _curve.keys; // 検索対象カーブの全キー。

            for (int i = 0; i < keys.Length; i++)
            {
                // 同じフレーム位置のキーか確認する。
                if (Mathf.Abs(keys[i].time - _localTime) <= E_KEY_TIME_TOLERANCE)
                {
                    // 上書き対象となるキー番号を返す。
                    return i;
                }
            }

            return -1;
        }

        /// <summary>キー登録できない理由をDialogまたはConsoleへ表示します。</summary>
        private static void ReportFailure(
            string _message,
            bool _showDialog)
        {
            // Inspectorボタンからの操作でDialog表示を要求されたか確認する。
            if (_showDialog)
            {
                // 制作者がその場で原因を把握できるようDialogを表示する。
                EditorUtility.DisplayDialog("Camera Effect Key", _message, "OK");
            }
            else
            {
                // Shortcut操作を妨げないようConsoleへ理由を表示する。
                Debug.LogWarning(_message);
            }
        }
    }
}
