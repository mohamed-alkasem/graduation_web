using System.Collections.Concurrent;
using GraduationProject.Services.Interfaces;

namespace Graduation_Project.LiveChecks
{
    /// <summary>
    /// Captures every model-call attempt for reporting. Replaces NullAiCallObserver for
    /// the duration of the harness run only; the web application still records nothing.
    /// </summary>
    public sealed class RecordingObserver : IAiCallObserver
    {
        private readonly ConcurrentQueue<AiCallTelemetry> _all = new();

        /// <summary>Telemetry for the attempts made since <see cref="StartSegment"/>.</summary>
        private readonly ConcurrentQueue<AiCallTelemetry> _segment = new();

        public void Record(AiCallTelemetry telemetry)
        {
            _all.Enqueue(telemetry);
            _segment.Enqueue(telemetry);
        }

        public IReadOnlyList<AiCallTelemetry> All => _all.ToArray();

        public void StartSegment() => _segment.Clear();

        public IReadOnlyList<AiCallTelemetry> Segment => _segment.ToArray();

        /// <summary>
        /// Wall-clock time for a logical call: the sum of its attempts, so a call that
        /// retried is reported including the cost of the failed attempts.
        /// </summary>
        public long SegmentElapsedMs => Segment.Sum(t => t.ElapsedMilliseconds);

        public int SegmentAttemptCount => Segment.Count;
    }
}
