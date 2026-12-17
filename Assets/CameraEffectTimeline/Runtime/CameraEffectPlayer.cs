/*━━━━━━━━━
@file        CameraEffectPlayer.cs
@brief       通常Timeline内のCameraEffectTrackへScene参照を割り当てる
@author      24cu0312 久場洸太
@date 作成日 2026/12/01
最終更新日   2026/12/10
@remarks     演出一覧を持たずEffectSystemのTimeline再生へ完全統合する
━━━━━━━━━*/
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Unity.Cinemachine;

namespace CameraEffectTimeline
{
    /// <summary>CameraEffectTrackのBindingと演出終了後のCamera復元だけを担当します。</summary>
    [RequireComponent(typeof(CameraEffectBinding))]
    public sealed class CameraEffectPlayer : MonoBehaviour
    {
        [SerializeField] private CameraEffectBinding m_cameraBinding; // Camera Trackへ割り当てるScene参照。

        private PlayableDirector m_activeDirector; // 現在Camera Trackを再生しているEffect用Director。
        private Camera m_savedCamera; // 演出開始前の状態を復元する対象Camera。
        private Vector3 m_savedPosition; // 演出開始前のCameraワールド位置。
        private Quaternion m_savedRotation; // 演出開始前のCameraワールド回転。
        private float m_savedFieldOfView; // 演出開始前の垂直視野角。
        private CinemachineBrain m_savedCinemachineBrain; // 演出中のCamera上書きを一時停止するBrain。
        private bool b_m_savedCinemachineBrainEnabled; // 演出開始前のBrain有効状態。
        private bool b_m_hasSavedCameraState; // 復元可能な開始前状態を保持しているか。

        public bool IsPlaying =>
            m_activeDirector != null
            && m_activeDirector.state == PlayState.Playing;

        private void Awake()
        {
            EnsureBindingReference();
            EnsureSceneReferences();
        }

        private void OnDisable()
        {
            UnsubscribeDirectorStopped();
            RestoreCameraState();
        }

        /// <summary>通常Effect TimelineにCamera Trackがある場合だけBindingと復元を準備します。</summary>
        public bool PrepareTimeline(
            PlayableAsset _timeline,
            PlayableDirector _director)
        {
            EnsureBindingReference();
            EnsureSceneReferences();
            TimelineAsset timeline = _timeline as TimelineAsset; // Camera Trackを検索する通常Effect Timeline。

            // Timeline、Director、BindingがCamera演出を再生可能な状態か確認します。
            if (timeline == null
                || _director == null
                || m_cameraBinding == null
                || !m_cameraBinding.HasRequiredReferences())
            {
                return false;
            }

            bool b_hasCameraTrack = false; // Timeline内にCameraEffectTrackが含まれるか。
            foreach (TrackAsset track in timeline.GetOutputTracks())
            {
                // 通常Trackは変更せず、CameraEffectTrackだけへScene Bindingを設定します。
                if (track is CameraEffectTrack)
                {
                    _director.SetGenericBinding(track, m_cameraBinding);
                    b_hasCameraTrack = true;
                }
            }

            // Camera Trackを含まない通常EffectではCamera状態を保存しません。
            if (!b_hasCameraTrack)
            {
                return false;
            }

            StopEffect();
            SaveCameraState();
            SuspendCinemachineControl();
            m_activeDirector = _director;
            SubscribeDirectorStopped();
            return true;
        }

        /// <summary>Camera Trackを含むTimelineを停止して演出開始前の状態へ戻します。</summary>
        public void StopEffect()
        {
            PlayableDirector activeDirector = m_activeDirector; // 今回停止するCamera TimelineのDirector。
            UnsubscribeDirectorStopped();
            m_activeDirector = null;

            // 再生中のCamera Timelineがある場合だけDirectorを停止します。
            if (activeDirector != null
                && activeDirector.state == PlayState.Playing)
            {
                activeDirector.Stop();
            }

            RestoreCameraState();
        }

        /// <summary>同じObjectにあるCamera Bindingを未設定時だけ取得します。</summary>
        private void EnsureBindingReference()
        {
            // Inspector参照が未設定の場合だけ同一Objectから補完します。
            if (m_cameraBinding == null)
            {
                m_cameraBinding = GetComponent<CameraEffectBinding>();
            }
        }

        /// <summary>CameraとPivotが未設定でもCamera Timelineを確認できる状態へ補完します。</summary>
        private void EnsureSceneReferences()
        {
            // Bindingを取得できた場合だけScene参照の自動補完を依頼します。
            if (m_cameraBinding != null)
            {
                m_cameraBinding.EnsureRequiredReferences();
            }
        }

        /// <summary>演出開始前の位置、回転、視野角を一組として保存します。</summary>
        private void SaveCameraState()
        {
            Camera targetCamera =
                m_cameraBinding != null
                    ? m_cameraBinding.TargetCamera
                    : null; // 今回Timelineが操作するCamera。

            // 復元対象Cameraが設定されているか確認します。
            if (targetCamera == null)
            {
                b_m_hasSavedCameraState = false;
                return;
            }

            m_savedCamera = targetCamera;
            m_savedPosition = targetCamera.transform.position;
            m_savedRotation = targetCamera.transform.rotation;
            m_savedFieldOfView = targetCamera.fieldOfView;
            b_m_hasSavedCameraState = true;
        }

        /// <summary>演出開始前に保存したCamera状態へ戻します。</summary>
        private void RestoreCameraState()
        {
            // 保存済みCameraが有効な場合だけ、演出前の状態を復元します。
            if (!b_m_hasSavedCameraState || m_savedCamera == null)
            {
                b_m_hasSavedCameraState = false;
                RestoreCinemachineControl();
                return;
            }

            m_savedCamera.transform.SetPositionAndRotation(
                m_savedPosition,
                m_savedRotation);
            m_savedCamera.fieldOfView = m_savedFieldOfView;
            b_m_hasSavedCameraState = false;
            m_savedCamera = null;
            RestoreCinemachineControl();
        }

        /// <summary>TimelineがCameraを制御できるよう演出中だけCinemachineBrainを停止します。</summary>
        private void SuspendCinemachineControl()
        {
            m_savedCinemachineBrain =
                m_savedCamera != null
                    ? m_savedCamera.GetComponent<CinemachineBrain>()
                    : null; // Timelineと同じ出力Cameraを制御しているBrain。

            // CinemachineBrainが存在する場合だけ開始前状態を保存して停止します。
            if (m_savedCinemachineBrain != null)
            {
                b_m_savedCinemachineBrainEnabled = m_savedCinemachineBrain.enabled;
                m_savedCinemachineBrain.enabled = false;
            }
        }

        /// <summary>演出開始前に有効だったCinemachineBrainだけを再度有効にします。</summary>
        private void RestoreCinemachineControl()
        {
            // 保存したBrainが破棄されていない場合だけ元の有効状態へ戻します。
            if (m_savedCinemachineBrain != null)
            {
                m_savedCinemachineBrain.enabled = b_m_savedCinemachineBrainEnabled;
            }

            m_savedCinemachineBrain = null;
            b_m_savedCinemachineBrainEnabled = false;
        }

        /// <summary>現在のEffect Director終了通知へCamera復元処理を登録します。</summary>
        private void SubscribeDirectorStopped()
        {
            // Camera TimelineのDirectorが設定済みの場合だけ終了通知を登録します。
            if (m_activeDirector != null)
            {
                m_activeDirector.stopped -= HandleDirectorStopped;
                m_activeDirector.stopped += HandleDirectorStopped;
            }
        }

        /// <summary>現在登録中のEffect Director終了通知を解除します。</summary>
        private void UnsubscribeDirectorStopped()
        {
            // 破棄済みDirectorへアクセスしないため、参照の有効性を確認します。
            if (m_activeDirector != null)
            {
                m_activeDirector.stopped -= HandleDirectorStopped;
            }
        }

        /// <summary>Effect Timeline終了時にCamera状態を復元します。</summary>
        private void HandleDirectorStopped(PlayableDirector _director)
        {
            UnsubscribeDirectorStopped();
            m_activeDirector = null;
            RestoreCameraState();
        }
    }
}
