/*━━━━━━━━━
@file        CameraEffectClip.cs
@brief       カメラ演出用Timelineクリップを生成する
@author      24cu0312 久場洸太
@date 作成日 2026/12/01
最終更新日   2026/12/01
@remarks     Clip CurvesからBehaviourの各値を編集する
━━━━━━━━━*/
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace CameraEffectTimeline
{
    /// <summary>Timelineへ配置するカメラ演出クリップです。</summary>
    public sealed class CameraEffectClip : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField] private CameraEffectBehaviour m_template = new CameraEffectBehaviour(); // Timelineで補間する演出値。

        public ClipCaps clipCaps => ClipCaps.Blending | ClipCaps.ClipIn | ClipCaps.SpeedMultiplier;

        public override Playable CreatePlayable(
            PlayableGraph _graph,
            GameObject _owner)
        {
            return ScriptPlayable<CameraEffectBehaviour>.Create(_graph, m_template);
        }
    }
}
