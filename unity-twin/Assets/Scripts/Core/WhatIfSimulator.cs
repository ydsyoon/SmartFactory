using System;
using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    public sealed class WhatIfScenario
    {
        public double ArrivalInterval { get; set; } = 7;
        public double[] CycleSeconds { get; set; } = { 10, 10, 10, 10 };
        public int BufferCapacity { get; set; } = 2;
        public double NgRate { get; set; } = 0.3;
        public double RepairSeconds { get; set; } = 15;
        public double MtbfSeconds { get; set; } = 250;
        public double MttrSeconds { get; set; } = 6;
        public double HorizonSeconds { get; set; } = 4 * 3600;
        public double StepSeconds { get; set; } = 0.1;
        public int Seed { get; set; } = 20261210;

        public WhatIfScenario Clone()
        {
            var c = (WhatIfScenario)MemberwiseClone();
            c.CycleSeconds = (double[])CycleSeconds.Clone();
            return c;
        }

        public static WhatIfScenario FromAnalytics(LineAnalytics analytics, double arrivalInterval, double ngRate)
        {
            var s = new WhatIfScenario { ArrivalInterval = arrivalInterval, NgRate = ngRate };
            for (int i = 0; i < LineAnalytics.MainZones.Length; i++) s.CycleSeconds[i] = analytics.StageSeconds(LineAnalytics.MainZones[i]);
            s.RepairSeconds = analytics.StageSeconds(LineAnalytics.RepairZone);
            return s;
        }
    }

    public sealed class StationResult
    {
        public string ZoneId { get; internal set; }
        public double Utilization { get; internal set; }
        public double Blocked { get; internal set; }
        public double Starved { get; internal set; }
        public double Down { get; internal set; }
    }

    public sealed class WhatIfResult
    {
        public double ThroughputPerHour { get; internal set; }
        public double AvgLeadTime { get; internal set; }
        public double AvgWip { get; internal set; }
        public int Completed { get; internal set; }
        public int Reworked { get; internal set; }
        public int ArrivalBacklog { get; internal set; }
        public StationResult[] Stations { get; internal set; }
        public string Bottleneck { get; internal set; }
    }

    public static class WhatIfSimulator
    {
        private sealed class Job
        {
            public double Start;
            public bool Repaired;
        }

        private sealed class Station
        {
            public readonly Queue<Job> Buffer = new Queue<Job>();
            public Job Current;
            public double Remaining;
            public bool Finished;
            public double DownUntil = -1;
            public double Busy, Blocked, Starved, Down;
        }

        public static WhatIfResult Run(WhatIfScenario sc)
        {
            if (sc == null) throw new ArgumentNullException(nameof(sc));
            if (sc.CycleSeconds == null || sc.CycleSeconds.Length != LineAnalytics.MainZones.Length)
                throw new ArgumentException("CycleSeconds must have one entry per main zone");
            var rng = new Random(sc.Seed);
            int n = sc.CycleSeconds.Length;
            var stations = new Station[n];
            for (int i = 0; i < n; i++) stations[i] = new Station();
            var repair = new Station();
            double dt = Math.Max(0.01, sc.StepSeconds);
            double warmup = Math.Min(600, sc.HorizonSeconds * 0.1);
            double nextArrival = 0;
            int backlog = 0, completed = 0, reworked = 0, wipJobs = 0;
            double leadSum = 0, wipIntegral = 0;
            long steps = (long)Math.Ceiling(sc.HorizonSeconds / dt);

            for (long k = 0; k < steps; k++)
            {
                double t = k * dt;
                bool measure = t >= warmup;
                while (t >= nextArrival)
                {
                    backlog++;
                    nextArrival += Math.Max(0.1, sc.ArrivalInterval);
                }
                while (backlog > 0 && Accept(stations[0], sc.BufferCapacity))
                {
                    Put(stations[0], new Job { Start = t }, sc.CycleSeconds[0]);
                    backlog--;
                    wipJobs++;
                }

                if (repair.Current != null && !repair.Finished)
                {
                    repair.Remaining -= dt;
                    if (measure) repair.Busy += dt;
                    if (repair.Remaining <= 0) repair.Finished = true;
                }
                if (repair.Finished)
                {
                    var job = repair.Current;
                    job.Repaired = true;
                    var insp = stations[n - 1];
                    if (insp.Current == null && insp.Buffer.Count == 0) Start(insp, job, sc.CycleSeconds[n - 1]);
                    else insp.Buffer.Enqueue(job);
                    repair.Current = null;
                    repair.Finished = false;
                }
                if (repair.Current == null && repair.Buffer.Count > 0) Start(repair, repair.Buffer.Dequeue(), sc.RepairSeconds);

                for (int s = n - 1; s >= 0; s--)
                {
                    var st = stations[s];
                    if (st.DownUntil > t)
                    {
                        if (measure) st.Down += dt;
                        continue;
                    }
                    if (st.Current != null && !st.Finished)
                    {
                        if (sc.MtbfSeconds > 0 && rng.NextDouble() < dt / sc.MtbfSeconds)
                        {
                            st.DownUntil = t + sc.MttrSeconds;
                            if (measure) st.Down += dt;
                            continue;
                        }
                        st.Remaining -= dt;
                        if (measure) st.Busy += dt;
                        if (st.Remaining <= 0) st.Finished = true;
                    }
                    if (st.Finished)
                    {
                        var job = st.Current;
                        bool moved;
                        if (s == n - 1)
                        {
                            if (!job.Repaired && rng.NextDouble() < sc.NgRate)
                            {
                                repair.Buffer.Enqueue(job);
                                if (measure) reworked++;
                            }
                            else
                            {
                                wipJobs--;
                                if (measure)
                                {
                                    completed++;
                                    leadSum += t + dt - job.Start;
                                }
                            }
                            moved = true;
                        }
                        else if (Accept(stations[s + 1], sc.BufferCapacity))
                        {
                            Put(stations[s + 1], job, sc.CycleSeconds[s + 1]);
                            moved = true;
                        }
                        else
                        {
                            moved = false;
                        }
                        if (moved)
                        {
                            st.Current = null;
                            st.Finished = false;
                        }
                        else if (measure)
                        {
                            st.Blocked += dt;
                        }
                    }
                    if (st.Current == null)
                    {
                        if (st.Buffer.Count > 0) Start(st, st.Buffer.Dequeue(), sc.CycleSeconds[s]);
                        else if (measure) st.Starved += dt;
                    }
                }
                if (measure) wipIntegral += wipJobs * dt;
            }

            double span = Math.Max(dt, sc.HorizonSeconds - warmup);
            var result = new WhatIfResult
            {
                ThroughputPerHour = completed * 3600.0 / span,
                AvgLeadTime = completed == 0 ? 0 : leadSum / completed,
                AvgWip = wipIntegral / span,
                Completed = completed,
                Reworked = reworked,
                ArrivalBacklog = backlog,
                Stations = new StationResult[n],
            };
            double worst = -1;
            for (int i = 0; i < n; i++)
            {
                var st = stations[i];
                var r = new StationResult
                {
                    ZoneId = LineAnalytics.MainZones[i],
                    Utilization = st.Busy / span,
                    Blocked = st.Blocked / span,
                    Starved = st.Starved / span,
                    Down = st.Down / span,
                };
                result.Stations[i] = r;
                double load = r.Utilization + r.Down;
                if (load > worst)
                {
                    worst = load;
                    result.Bottleneck = r.ZoneId;
                }
            }
            return result;
        }

        private static bool Accept(Station st, int capacity) =>
            (st.Current == null && st.Buffer.Count == 0) || st.Buffer.Count < capacity;

        private static void Put(Station st, Job job, double cycle)
        {
            if (st.Current == null && st.Buffer.Count == 0) Start(st, job, cycle);
            else st.Buffer.Enqueue(job);
        }

        private static void Start(Station st, Job job, double cycle)
        {
            st.Current = job;
            st.Remaining = Math.Max(0.01, cycle);
            st.Finished = false;
        }
    }
}