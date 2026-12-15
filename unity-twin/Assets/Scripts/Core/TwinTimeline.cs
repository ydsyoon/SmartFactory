using System;
using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    public enum TimelineMode
    {
        Live,
        Replay,
    }

    public sealed class TwinTimeline
    {
        private readonly struct Record
        {
            public readonly double Time;
            public readonly object Message;

            public Record(double time, object message)
            {
                Time = time;
                Message = message;
            }
        }

        private readonly List<Record> records = new List<Record>();
        private readonly TwinState state;
        private readonly Action<object, double> observer;
        private int cursor;

        public TwinTimeline(TwinState state, Action<object, double> observer = null)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.observer = observer;
        }

        public double WindowSeconds { get; set; } = 600;
        public int MaxRecords { get; set; } = 200000;
        public TimelineMode Mode { get; private set; } = TimelineMode.Live;
        public double Playhead { get; private set; }
        public double Speed { get; set; } = 1;
        public bool Paused { get; set; }
        public int Count => records.Count;
        public double Start => records.Count == 0 ? 0 : records[0].Time;
        public double End { get; private set; }

        public event Action Rebuilt;

        public void Ingest(object message, double now)
        {
            if (message == null) return;
            records.Add(new Record(now, message));
            if (now > End) End = now;
            Trim(now);
            if (Mode == TimelineMode.Live)
            {
                Deliver(message, now);
                cursor = records.Count;
                Playhead = now;
            }
        }

        public void Tick(double now)
        {
            if (now > End) End = now;
            if (Mode == TimelineMode.Live)
            {
                Playhead = now;
                state.PruneStale(now);
                return;
            }
            Trim(now);
        }

        public void AdvanceReplay(double realDelta)
        {
            if (Mode != TimelineMode.Replay || Paused) return;
            Playhead = Math.Min(End, Playhead + realDelta * Speed);
            PlayTo(Playhead);
            if (Playhead >= End) GoLive();
        }

        public void Seek(double time)
        {
            Mode = TimelineMode.Replay;
            double target = Math.Max(Start, Math.Min(End, time));
            if (target < Playhead || cursor == 0) Rebuild(target);
            else PlayTo(target);
            Playhead = target;
        }

        public void SeekFraction(double fraction) => Seek(Start + (End - Start) * Math.Max(0, Math.Min(1, fraction)));

        public double Fraction => End <= Start ? 1 : (Playhead - Start) / (End - Start);

        public void GoLive()
        {
            if (Mode == TimelineMode.Live) return;
            Mode = TimelineMode.Live;
            Paused = false;
            Rebuild(double.PositiveInfinity);
            Playhead = End;
        }

        public void Clear()
        {
            records.Clear();
            cursor = 0;
            Playhead = 0;
            End = 0;
            Mode = TimelineMode.Live;
            Paused = false;
        }

        private void Rebuild(double until)
        {
            state.Clear();
            cursor = 0;
            Rebuilt?.Invoke();
            PlayTo(until);
        }

        private void PlayTo(double until)
        {
            while (cursor < records.Count && records[cursor].Time <= until)
            {
                var r = records[cursor++];
                Deliver(r.Message, r.Time);
            }
            if (!double.IsInfinity(until)) state.PruneStale(until);
        }

        private void Deliver(object message, double time)
        {
            state.Apply(message, time);
            observer?.Invoke(message, time);
        }

        private void Trim(double now)
        {
            int drop = 0;
            double limit = now - WindowSeconds;
            while (drop < records.Count && (records[drop].Time < limit || records.Count - drop > MaxRecords)) drop++;
            if (Mode == TimelineMode.Replay) drop = Math.Min(drop, cursor);
            if (drop <= 0) return;
            records.RemoveRange(0, drop);
            cursor = Math.Max(0, cursor - drop);
        }
    }
}