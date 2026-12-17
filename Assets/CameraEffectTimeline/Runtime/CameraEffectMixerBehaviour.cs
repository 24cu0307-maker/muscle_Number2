/*━━━━━━━━━
@file        CameraEffectMixerBehaviour.cs
@brief       Timeline値からカメラ位置、回転、視野角を計算して反映する
@author      24cu0312 久場洸太
@date 作成日 2026/12/01
最終更新日   2026/12/01
@remarks     キャラクターピボットを基準に全操作を合成する
━━━━━━━━━*/
using UnityEngine;
using UnityEngine.Playables;

namespace CameraEffectTimeline
{
    /// <summary>有効なクリップを合成し、最終的なCamera Transformを作ります。</summary>
    public sealed class CameraEffectMixerBehaviour : PlayableBehaviour
    {
        private const float E_MIN_DIRECTION_SQR_MAGNITUDE = 0.0001f; // 注視回転を安全に計算できる最小距離。
        private const float E_MIN_ORBIT_DISTANCE = 0.01f; // ピボットとカメラの重なりを避ける最小距離。
        private const float E_MIN_FIELD_OF_VIEW = 1.0f; // Cameraへ設定可能な視野角の下限。
        private const float E_MAX_FIELD_OF_VIEW = 179.0f; // Cameraへ設定可能な視野角の上限。

        public override void ProcessFrame(
            Playable _playable,
            FrameData _info,
            object _playerData)
        {
            CameraEffectBinding binding = _playerData as CameraEffectBinding; // Timeline Trackへ設定されたScene参照。

            // EffectSystem共通Directorから再生され、Track Bindingが未設定か確認する。
            if (binding == null)
            {
                // 追加ファイルだけで導入できるようScene上のカメラ参照を自動取得する。
                binding = Object.FindFirstObjectByType<CameraEffectBinding>();
            }

            // カメラ演出の計算に必要な参照が揃っているか確認する。
            if (binding == null || !binding.HasRequiredReferences())
            {
                // 未設定のTrackはSceneを変更せず処理を終了する。
                return;
            }

            int inputCount = _playable.GetInputCount(); // Blend対象となるクリップ数。
            float totalWeight = 0.0f; // 有効なクリップの合計ウェイト。
            float orbitYaw = 0.0f; // Blend後の横旋回角。
            float orbitPitch = 0.0f; // Blend後の縦旋回角。
            float orbitDistance = 0.0f; // Blend後のピボット距離。
            Vector3 localPosition = Vector3.zero; // Blend後のカメラ相対移動量。
            Vector3 localEulerAngles = Vector3.zero; // Blend後のカメラ相対回転角。
            float fieldOfView = 0.0f; // Blend後の視野角。
            float dollyDistance = 0.0f; // Blend後の前後移動量。

            for (int i = 0; i < inputCount; i++)
            {
                float inputWeight = _playable.GetInputWeight(i); // 対象クリップのBlendウェイト。

                // 出力へ影響しないクリップか確認する。
                if (inputWeight <= 0.0f)
                {
                    // 無効なクリップを合成対象から除外する。
                    continue;
                }

                ScriptPlayable<CameraEffectBehaviour> inputPlayable =
                    (ScriptPlayable<CameraEffectBehaviour>)_playable.GetInput(i); // 対象クリップの再生値。
                CameraEffectBehaviour behaviour = inputPlayable.GetBehaviour(); // キーフレーム補間後の演出パラメーター。

                totalWeight += inputWeight;
                orbitYaw += behaviour.orbitYaw * inputWeight;
                orbitPitch += behaviour.orbitPitch * inputWeight;
                orbitDistance += behaviour.orbitDistance * inputWeight;
                localPosition += behaviour.cameraLocalPosition * inputWeight;
                localEulerAngles += behaviour.cameraLocalEulerAngles * inputWeight;
                fieldOfView += behaviour.fieldOfView * inputWeight;
                dollyDistance += behaviour.dollyDistance * inputWeight;
            }

            // 再生位置に有効なカメラ演出クリップがあるか確認する。
            if (totalWeight <= 0.0f)
            {
                // クリップ外ではカメラを変更しない。
                return;
            }

            float inverseWeight = 1.0f / totalWeight; // 合成値を正規化するための逆ウェイト。
            orbitYaw *= inverseWeight;
            orbitPitch *= inverseWeight;
            orbitDistance = Mathf.Max(orbitDistance * inverseWeight, E_MIN_ORBIT_DISTANCE);
            localPosition *= inverseWeight;
            localEulerAngles *= inverseWeight;
            fieldOfView *= inverseWeight;
            dollyDistance *= inverseWeight;

            ApplyCameraState(
                binding,
                orbitYaw,
                orbitPitch,
                orbitDistance,
                localPosition,
                localEulerAngles,
                fieldOfView,
                dollyDistance);
        }

        /// <summary>ピボット基準の値からCameraの最終状態を計算します。</summary>
        private static void ApplyCameraState(
            CameraEffectBinding _binding,
            float _orbitYaw,
            float _orbitPitch,
            float _orbitDistance,
            Vector3 _localPosition,
            Vector3 _localEulerAngles,
            float _fieldOfView,
            float _dollyDistance)
        {
            Transform pivot = _binding.CharacterPivot; // キャラクター中心の旋回基準。
            Camera targetCamera = _binding.TargetCamera; // 演出結果を反映するCamera。
            Quaternion orbitRotation =
                pivot.rotation * Quaternion.Euler(_orbitPitch, _orbitYaw, 0.0f); // キャラクター基準の旋回姿勢。
            Vector3 orbitPosition =
                pivot.position + orbitRotation * (Vector3.back * _orbitDistance); // 旋回角と距離から求めた基本位置。
            Vector3 lookDirection = pivot.position - orbitPosition; // キャラクターへ向ける注視方向。

            // ピボットとカメラ位置が十分に離れているか確認する。
            if (lookDirection.sqrMagnitude <= E_MIN_DIRECTION_SQR_MAGNITUDE)
            {
                // 回転を計算できない位置ではカメラを変更しない。
                return;
            }

            Quaternion lookRotation = Quaternion.LookRotation(lookDirection.normalized, pivot.up); // ピボットを画面中心へ向ける基本姿勢。
            Vector3 finalPosition =
                orbitPosition
                + lookRotation * _localPosition
                + lookRotation * (Vector3.forward * _dollyDistance); // 相対移動と独立した前後移動を加えた最終位置。
            Quaternion finalRotation =
                lookRotation * Quaternion.Euler(_localEulerAngles); // 注視姿勢へカメラ自体の回転を加えた最終姿勢。

            targetCamera.transform.SetPositionAndRotation(finalPosition, finalRotation);
            targetCamera.fieldOfView = Mathf.Clamp(
                _fieldOfView,
                E_MIN_FIELD_OF_VIEW,
                E_MAX_FIELD_OF_VIEW);
        }
    }
}
