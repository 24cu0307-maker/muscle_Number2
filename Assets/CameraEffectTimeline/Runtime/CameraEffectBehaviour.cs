/*━━━━━━━━━
@file        CameraEffectBehaviour.cs
@brief       Timelineクリップで補間するカメラ演出パラメーターを保持する
@author      24cu0312 久場洸太
@date 作成日 2026/12/01
最終更新日   2026/12/01
@remarks     各publicフィールドはTimelineのCurvesからキーフレーム設定できる
━━━━━━━━━*/
using System;
using UnityEngine;
using UnityEngine.Playables;

namespace CameraEffectTimeline
{
    /// <summary>1クリップ分のカメラ演出値です。</summary>
    [Serializable]
    public sealed class CameraEffectBehaviour : PlayableBehaviour
    {
        [Header("キャラクター中心のピボット回転")]
        [Tooltip("ピボットを中心にした横回転角です。")]
        public float orbitYaw; // キャラクター周囲の横旋回角。

        [Tooltip("ピボットを中心にした縦回転角です。")]
        public float orbitPitch = 10.0f; // キャラクター周囲の縦旋回角。

        [Tooltip("ピボットからカメラまでの基本距離です。")]
        [Min(0.01f)] public float orbitDistance = 5.0f; // ピボットからの基本距離。

        [Header("カメラ自体の移動と回転")]
        [Tooltip("注視姿勢を基準にしたカメラのローカル移動量です。")]
        public Vector3 cameraLocalPosition; // 注視姿勢を基準にした相対移動量。

        [Tooltip("注視姿勢へ加えるカメラ自体の回転角です。")]
        public Vector3 cameraLocalEulerAngles; // 注視姿勢へ加える相対回転角。

        [Header("レンズと前後移動")]
        [Tooltip("カメラの垂直視野角です。")]
        [Range(1.0f, 179.0f)] public float fieldOfView = 45.0f; // 画角演出に使用する垂直視野角。

        [Tooltip("正の値でキャラクターへ近づき、負の値で離れます。")]
        public float dollyDistance; // 注視方向に沿った前後移動量。
    }
}
