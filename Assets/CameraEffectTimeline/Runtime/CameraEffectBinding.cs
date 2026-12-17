/*━━━━━━━━━
@file        CameraEffectBinding.cs
@brief       Timelineから操作するカメラとキャラクターピボットを保持する
@author      24cu0312 久場洸太
@date 作成日 2026/12/01
最終更新日   2026/12/01
@remarks     Timeline専用のバインド先
━━━━━━━━━*/
using UnityEngine;

namespace CameraEffectTimeline
{
    /// <summary>Timelineカメラ演出が使用するScene参照をまとめます。</summary>
    public sealed class CameraEffectBinding : MonoBehaviour
    {
        private const string EAutoCameraName = "CameraEffect_AutoCamera"; // CameraがないSceneへ作成する確認用Camera名。
        private const string EAutoPivotName = "CameraEffect_AutoPivot"; // PivotがないSceneへ作成する旋回中心名。
        private const float EAutoCameraHeight = 1.5f; // 自動Cameraを一般的な人物の胸付近へ向ける高さ。
        private const float EAutoCameraDistance = 5.0f; // 自動Cameraから旋回中心までの確認しやすい距離。

        [Header("操作対象")]
        [Tooltip("演出で位置、回転、視野角を操作するCameraです。")]
        [SerializeField] private Camera m_targetCamera; // 演出結果を出力するカメラ。

        [Tooltip("キャラクターの胸や腰など、旋回の中心にするTransformです。")]
        [SerializeField] private Transform m_characterPivot; // 旋回と注視の基準にするTransform。

        public Camera TargetCamera => m_targetCamera;
        public Transform CharacterPivot => m_characterPivot;

        /// <summary>テストScene生成時に参照を設定します。</summary>
        public void Configure(
            Camera _targetCamera,
            Transform _characterPivot)
        {
            m_targetCamera = _targetCamera;
            m_characterPivot = _characterPivot;
        }

        /// <summary>演出の計算に必要な参照が設定済みか確認します。</summary>
        public bool HasRequiredReferences()
        {
            return m_targetCamera != null && m_characterPivot != null;
        }

        /// <summary>Scene参照がない場合に既存Cameraを取得し、必要なら確認用参照を自動作成します。</summary>
        public void EnsureRequiredReferences()
        {
            // InspectorでCameraが指定されていない場合だけScene内から補完します。
            if (m_targetCamera == null)
            {
                m_targetCamera = Camera.main;

                // MainCameraタグがないSceneでも既存Cameraを利用できるよう検索します。
                if (m_targetCamera == null)
                {
                    m_targetCamera = FindFirstObjectByType<Camera>();
                }

                // SceneにCamera自体がない場合は演出確認用Cameraを作成します。
                if (m_targetCamera == null)
                {
                    m_targetCamera = CreateFallbackCamera();
                }
            }

            // キャラクターPivotが指定されていない場合はCamera前方へ確認用Pivotを作成します。
            if (m_characterPivot == null)
            {
                GameObject pivotObject = new GameObject(EAutoPivotName); // 自動Camera演出の旋回中心。
                m_characterPivot = pivotObject.transform;
                m_characterPivot.position =
                    m_targetCamera.transform.position
                    + m_targetCamera.transform.forward * EAutoCameraDistance;
            }
        }

        /// <summary>Cameraが一つもないSceneで演出を表示する確認用Cameraを作成します。</summary>
        private static Camera CreateFallbackCamera()
        {
            GameObject cameraObject = new GameObject(
                EAutoCameraName,
                typeof(Camera),
                typeof(AudioListener)); // 映像と音を確認するための自動Camera。
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position =
                new Vector3(0.0f, EAutoCameraHeight, -EAutoCameraDistance);
            cameraObject.transform.rotation = Quaternion.identity;
            return cameraObject.GetComponent<Camera>();
        }
    }
}
