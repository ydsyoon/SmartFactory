using System;
using System.Collections.Generic;

namespace SmartFactory.Twin.Core
{
    /// <summary>
    /// 서버 없이 트윈을 시연하기 위한 오프라인 라인 시나리오. 실제 core-api 와 같은 메시지를 만든다.
    /// 차량은 BODY → PAINT → TRIM → INSP 스테이션에서 정차하고, 검사 NG 면 REPAIR 를 거쳐 재검사(OK) 후 라인을 벗어난다.
    /// </summary>
    public sealed class DemoFeed
    {
        public static readonly string[] DefectCodes = { "PT01", "BD02", "AS03", "EL04" };

        private sealed class Waypoint
        {
            public readonly float X;
            public readonly float Y;
            public readonly double Dwell;
            public readonly bool Inspect;
            public readonly string EquipId;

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

        public double SpawnInterval { get; set; } = 7;
        /// <summary>m/s</summary>
        public float Speed { get; set; } = 12f;
        public double StationDwell { get; set; } = 3;
        public double RepairDwell { get; set; } = 6;
        public double NgRate { get; set; } = 0.3;
        /// <summary>초당 설비 알람 발생 확률(설비별)</summary>
        public double AlarmRatePerSecond { get; set; } = 0.004;
        public double AlarmDuration { get; set; } = 6;
        /// <summary>위치 송신 주기(초). 실제 RTLS 리더처럼 이산적으로 보낸다.</summary>
        public double EmitInterval { get; set; } = 0.5;

        public int ActiveCars => cars.Count;

        public DemoFeed(int seed = 20261210)
        {
            random = new Random(seed);
            foreach (var e in FactoryLayout.Equipments) equips[e.EquipId] = new Equip();
        }

        /// <summary>now(초)까지 시뮬레이션을 진행하고 그동안 생성된 메시지를 반환한다.</summary>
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

            // 고정 0.1초 스텝: 프레임레이트와 무관하게 같은 시드면 같은 시나리오가 나오고, 큰 프레임 지연에도 스테이션을 건너뛰지 않는다.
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
            if (now >= nextSpawn)
            {
                Spawn(now);
                nextSpawn = now + SpawnInterval;
            }

            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var car = cars[i];
                Move(car, now, dt);
                if (now >= car.NextEmit || car.Done)
                {
                    EmitLocation(car, now);
                    car.NextEmit = now + EmitInterval;
                }
                if (car.Done) cars.RemoveAt(i);
            }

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
            if (car.Index >= car.Route.Count)
            {
                car.Done = true;
                return;
            }
            var wp = car.Route[car.Index];
            if (car.WaitUntil >= 0)
            {
                if (now < car.WaitUntil) return;
                car.WaitUntil = -1;
                Depart(car, wp, now);
                car.Index++;
                return;
            }

            float dx = wp.X - car.X;
            float dy = wp.Y - car.Y;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            float step = (float)(Speed * dt);
            if (dist > step)
            {
                car.X += dx / dist * step;
                car.Y += dy / dist * step;
                return;
            }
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

            // NG: 수리장으로 우회 → 검사 스테이션에서 재검사
            var repair = FactoryLayout.FindZone("REPAIR");
            car.Repaired = true;
            car.Route.Insert(car.Index + 1, new Waypoint(repair.CenterX, repair.CenterY, RepairDwell));
            car.Route.Insert(car.Index + 2, new Waypoint(wp.X, wp.Y, StationDwell, true, wp.EquipId));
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
