using System;
using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    public sealed class DemoFeed
    {
        public static readonly string[] DefectCodes = { "PT01", "BD02", "AS03", "EL04" };

        public const float Gap = 7f;
        private const float Epsilon = 1e-3f;
        private const float ReturnOffset = 8f;
        private const float ExitDepth = 5.5f;

        private sealed class Waypoint
        {
            public readonly float X;
            public readonly float Y;
            public readonly double Dwell;
            public readonly bool Inspect;
            public readonly string EquipId;
            public bool Lift;
            public bool Merge;

            public Waypoint(float x, float y, double dwell, bool inspect = false, string equipId = null)
            {
                X = x;
                Y = y;
                Dwell = dwell;
                Inspect = inspect;
                EquipId = equipId;
            }
        }

        private sealed class Car
        {
            public string TagId;
            public string Vin;
            public float X;
            public float Y;
            public readonly List<Waypoint> Route = new List<Waypoint>();
            public int Index;
            public double WaitUntil = -1;
            public double NextEmit;
            public bool Repaired;
            public bool Done;

            public Waypoint Target => Index < Route.Count ? Route[Index] : null;
            public bool Merging => WaitUntil < 0 && Target != null && Target.Merge;
        }

        private sealed class Equip
        {
            public string Status = "RUN";
            public long Counter;
            public double AlarmUntil = -1;
            public double NextReport;
        }

        private readonly Random random;
        private const double StepSeconds = 0.1;

        private readonly List<Car> cars = new List<Car>();
        private readonly Dictionary<string, Equip> equips = new Dictionary<string, Equip>();
        private readonly List<object> output = new List<object>();
        private double startTime = double.NaN;
        private double lastTime;
        private long steps;
        private double nextSpawn;
        private double nextAlarmCheck;
        private int seq;
        private Car liftOwner;

        public double SpawnInterval { get; set; } = 7;
        public float Speed { get; set; } = 12f;
        public double StationDwell { get; set; } = 3;
        public double RepairDwell { get; set; } = 6;
        public double NgRate { get; set; } = 0.3;
        public double AlarmRatePerSecond { get; set; } = 0.004;
        public double AlarmDuration { get; set; } = 6;
        public double EmitInterval { get; set; } = 0.5;

        public int ActiveCars => cars.Count;

        public static float ReturnLaneX => FactoryLayout.FindZone("REPAIR").X0 + ReturnOffset;

        public DemoFeed(int seed = 20261210)
        {
            random = new Random(seed);
            foreach (var e in FactoryLayout.Equipments) equips[e.EquipId] = new Equip();
        }

        public IEnumerable<(string TagId, float X, float Y)> Positions()
        {
            foreach (var c in cars) yield return (c.TagId, c.X, c.Y);
        }

        public IReadOnlyList<object> Update(double now)
        {
            output.Clear();
            if (double.IsNaN(startTime))
            {
                startTime = now;
                lastTime = now;
                nextSpawn = now;
                nextAlarmCheck = now + 1;
                foreach (var kv in equips) ReportEquipment(kv.Key, kv.Value, now);
            }

            while (true)
            {
                double t = startTime + (steps + 1) * StepSeconds;
                if (t > now) break;
                steps++;
                Step(t, t - lastTime);
                lastTime = t;
            }
            return output;
        }

        private void Step(double now, double dt)
        {
            if (now >= nextSpawn && IsClear(null, 2, FactoryLayout.LineY))
            {
                Spawn(now);
                nextSpawn = now + SpawnInterval;
            }

            foreach (var car in cars)
            {
                Move(car, now, dt);
                if (now >= car.NextEmit || car.Done)
                {
                    EmitLocation(car, now);
                    car.NextEmit = now + EmitInterval;
                }
            }
            cars.RemoveAll(c => c.Done);

            UpdateEquipments(now);
        }

        private void Spawn(double now)
        {
            seq++;
            var car = new Car
            {
                TagId = "TAG-DEMO-" + seq.ToString("D4"),
                Vin = "KMHDEMO" + seq.ToString("D10"),
                X = 2,
                Y = FactoryLayout.LineY,
                NextEmit = now,
            };
            foreach (var e in FactoryLayout.Equipments)
            {
                var zone = FactoryLayout.FindZone(e.ProcessCode);
                car.Route.Add(new Waypoint(zone.CenterX, FactoryLayout.LineY, StationDwell, e.ProcessCode == "INSP", e.EquipId));
            }
            car.Route.Add(new Waypoint(FactoryLayout.Width + 8, FactoryLayout.LineY, 0));
            cars.Add(car);
        }

        private void Move(Car car, double now, double dt)
        {
            var wp = car.Target;
            if (wp == null)
            {
                car.Done = true;
                return;
            }
            if (car.WaitUntil >= 0)
            {
                if (now < car.WaitUntil) return;
                car.WaitUntil = -1;
                if (wp.Lift && liftOwner == car) liftOwner = null;
                Depart(car, wp, now);
                car.Index++;
                return;
            }

            if (wp.Lift)
            {
                if (liftOwner != null && liftOwner != car) return;
                liftOwner = car;
            }

            float dx = wp.X - car.X;
            float dy = wp.Y - car.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            float step = Math.Min((float)(Speed * dt), dist);
            float limit = MergeLimit(car);

            for (int k = 0; k < 4; k++, step *= 0.5f)
            {
                float nx = dist > 0 ? car.X + dx / dist * step : car.X;
                float ny = dist > 0 ? car.Y + dy / dist * step : car.Y;
                if (nx > limit && car.X <= limit + Epsilon) nx = Math.Max(car.X, limit);
                if (!IsClear(car, nx, ny)) continue;
                car.X = nx;
                car.Y = ny;
                break;
            }

            if (Math.Abs(wp.X - car.X) > Epsilon || Math.Abs(wp.Y - car.Y) > Epsilon) return;
            car.X = wp.X;
            car.Y = wp.Y;
            if (wp.Dwell > 0)
            {
                car.WaitUntil = now + wp.Dwell;
            }
            else
            {
                car.Index++;
            }
        }

        private float MergeLimit(Car car)
        {
            if (Math.Abs(car.Y - FactoryLayout.LineY) > Epsilon) return float.MaxValue;
            float mergeX = ReturnLaneX;
            if (car.X > mergeX - Gap + Epsilon) return float.MaxValue;
            foreach (var other in cars)
            {
                if (other != car && other.Merging) return mergeX - Gap;
            }
            return float.MaxValue;
        }

        private bool IsClear(Car car, float nx, float ny)
        {
            foreach (var other in cars)
            {
                if (other == car) continue;
                float ox = other.X - nx;
                float oy = other.Y - ny;
                float next = ox * ox + oy * oy;
                if (next >= Gap * Gap - Epsilon) continue;
                if (car == null) return false;
                float cx = other.X - car.X;
                float cy = other.Y - car.Y;
                if (next < cx * cx + cy * cy - Epsilon) return false;
            }
            return true;
        }

        private void Depart(Car car, Waypoint wp, double now)
        {
            if (wp.EquipId != null && equips.TryGetValue(wp.EquipId, out var eq))
            {
                eq.Counter++;
            }
            if (!wp.Inspect) return;

            bool ng = !car.Repaired && random.NextDouble() < NgRate;
            output.Add(new InspectionMessage
            {
                vin = car.Vin,
                result = ng ? "NG" : "OK",
                defectCode = ng ? DefectCodes[random.Next(DefectCodes.Length)] : null,
                terminalId = "PDA-DEMO-01",
                judgedAt = Stamp(now),
            });
            if (!ng) return;

            var repair = FactoryLayout.FindZone("REPAIR");
            float exitY = repair.Y0 + repair.Depth - ExitDepth;
            float returnX = ReturnLaneX;
            float holdY = FactoryLayout.LineY + Gap + 1f;
            car.Repaired = true;
            int at = car.Index + 1;
            car.Route.InsertRange(at, new[]
            {
                new Waypoint(wp.X, repair.CenterY, RepairDwell) { Lift = true },
                new Waypoint(wp.X, exitY, 0),
                new Waypoint(returnX, exitY, 0),
                new Waypoint(returnX, holdY, 0),
                new Waypoint(returnX, FactoryLayout.LineY, 0) { Merge = true },
                new Waypoint(wp.X, wp.Y, StationDwell, true, wp.EquipId),
            });
        }

        private void EmitLocation(Car car, double now)
        {
            var zone = FactoryLayout.Locate(car.X, car.Y);
            output.Add(new LocationMessage
            {
                tagId = car.TagId,
                vin = car.Vin,
                x = car.X,
                y = car.Y,
                zoneId = zone?.ZoneId,
                readAt = Stamp(now),
            });
        }

        private void UpdateEquipments(double now)
        {
            bool check = now >= nextAlarmCheck;
            if (check) nextAlarmCheck = now + 1;

            foreach (var kv in equips)
            {
                var eq = kv.Value;
                if (eq.Status == "ALARM" && now >= eq.AlarmUntil)
                {
                    eq.Status = "RUN";
                    ReportEquipment(kv.Key, eq, now);
                }
                else if (check && eq.Status == "RUN" && random.NextDouble() < AlarmRatePerSecond)
                {
                    eq.Status = "ALARM";
                    eq.AlarmUntil = now + AlarmDuration;
                    output.Add(new AlarmMessage
                    {
                        level = "CRITICAL",
                        source = kv.Key,
                        message = "설비 알람 발생 (PLC state=2) [데모]",
                        createdAt = Stamp(now),
                    });
                    ReportEquipment(kv.Key, eq, now);
                }
                else if (now >= eq.NextReport)
                {
                    ReportEquipment(kv.Key, eq, now);
                }
            }
        }

        private void ReportEquipment(string equipId, Equip eq, double now)
        {
            eq.NextReport = now + 5;
            output.Add(new EquipmentMessage { equipId = equipId, status = eq.Status, counter = eq.Counter, collectedAt = Stamp(now) });
        }

        private static string Stamp(double seconds) => "T+" + seconds.ToString("0.0") + "s";
    }
}
