using System;
using System.Diagnostics;
using UnityEngine;

namespace Void2610.LiminalPalette
{
    /// <summary>
    /// 完了を毎フレーム確かめて待つコマンドの締め切り。1 フレームがどれだけ固まっても、ゲームの時間が 1 フレームに進む上限 (Time.maximumDeltaTime) までしか数えない。
    /// 実時間のまま測ると、混んだ機械で数秒固まったとき、固まった直後に一度確かめただけで時間切れになる
    /// </summary>
    public sealed class PollDeadline
    {
        private readonly double _timeoutSeconds;
        private readonly double _maxFrameSeconds;
        private readonly Stopwatch _sinceLastPoll = Stopwatch.StartNew();
        private double _countedSeconds;

        public PollDeadline(double timeoutSeconds) : this(timeoutSeconds, Time.maximumDeltaTime)
        {
        }

        internal PollDeadline(double timeoutSeconds, double maxFrameSeconds)
        {
            _timeoutSeconds = timeoutSeconds;
            _maxFrameSeconds = maxFrameSeconds;
        }

        /// <summary>前に呼んでから過ぎた時間を数え、締め切りを過ぎたかを返す。毎フレーム 1 回呼ぶ</summary>
        public bool HasPassed()
        {
            var seconds = _sinceLastPoll.Elapsed.TotalSeconds;
            _sinceLastPoll.Restart();
            return Count(seconds);
        }

        internal bool Count(double secondsSinceLastPoll)
        {
            _countedSeconds += Math.Min(secondsSinceLastPoll, _maxFrameSeconds);
            return _countedSeconds >= _timeoutSeconds;
        }
    }
}
