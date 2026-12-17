/*━━━━━━━━━
@file        CameraEffectTrack.cs
@brief       CameraEffectBindingへカメラ演出を出力するTimeline Track
@author      24cu0312 久場洸太
@date 作成日 2026/12/01
最終更新日   2026/12/01
@remarks     複数クリップのBlendにも対応する
━━━━━━━━━*/
using UnityEngine.Timeline;

namespace CameraEffectTimeline
{
    /// <summary>カメラ演出クリップを配置するTimeline Trackです。</summary>
    [TrackColor(0.20f, 0.65f, 0.95f)]
    [TrackClipType(typeof(CameraEffectClip))]
    [TrackBindingType(typeof(CameraEffectBinding))]
    public sealed class CameraEffectTrack : TrackAsset
    {
        public override UnityEngine.Playables.Playable CreateTrackMixer(
            UnityEngine.Playables.PlayableGraph _graph,
            UnityEngine.GameObject _go,
            int _inputCount)
        {
            return UnityEngine.Playables.ScriptPlayable<CameraEffectMixerBehaviour>.Create(
                _graph,
                _inputCount);
        }
    }
}
