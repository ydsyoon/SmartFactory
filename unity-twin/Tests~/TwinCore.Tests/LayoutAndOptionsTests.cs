using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class LayoutAndOptionsTests
    {
        private static string MigrationDir()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "backend"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir.FullName, "backend", "core-api", "src", "main", "resources", "db", "migration");
        }

        [Fact]
        public void Zones_match_tag_db_polygons()
        {
            string sql = File.ReadAllText(Path.Combine(MigrationDir(), "tag", "V2__seed_zone_reader.sql"))
                         + File.ReadAllText(Path.Combine(MigrationDir(), "tag", "V3__repair_zone.sql"));
            var polygons = Regex.Matches(sql, @"'(\[\[.*?\]\])'::jsonb.*?'(Z-[A-Z]+)'|'(Z-[A-Z]+)',\s*'[A-Z]+',\s*'[^']*',\s*'(\[\[.*?\]\])'");
            Assert.Equal(5, polygons.Count);

            foreach (Match m in polygons)
            {
                string poly = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[4].Value;
                string zoneId = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                var nums = Regex.Matches(poly, @"-?\d+(\.\d+)?").Select(n => float.Parse(n.Value)).ToArray();
                var xs = nums.Where((_, i) => i % 2 == 0).ToArray();
                var ys = nums.Where((_, i) => i % 2 == 1).ToArray();

                var z = FactoryLayout.FindZone(zoneId);
                Assert.NotNull(z);
                Assert.Equal(xs.Min(), z.X0);
                Assert.Equal(ys.Min(), z.Y0);
                Assert.Equal(xs.Max() - xs.Min(), z.Width);
                Assert.Equal(ys.Max() - ys.Min(), z.Depth);
            }
        }

        [Fact]
        public void Equipments_match_mes_db_seed_and_sit_in_their_process_zone()
        {
            string sql = File.ReadAllText(Path.Combine(MigrationDir(), "mes", "V2__seed_equipment.sql"));
            var seeded = Regex.Matches(sql, @"\('(EQ-[A-Z]+-\d+)',\s*'([A-Z]+)'")
                .Select(m => (id: m.Groups[1].Value, process: m.Groups[2].Value)).OrderBy(e => e.id).ToList();
            var layout = FactoryLayout.Equipments.Select(e => (id: e.EquipId, process: e.ProcessCode)).OrderBy(e => e.id).ToList();
            Assert.Equal(seeded, layout);

            foreach (var e in FactoryLayout.Equipments)
            {
                Assert.Equal(e.ProcessCode, FactoryLayout.Locate(e.X, e.Y)?.ProcessCode);
            }
        }

        [Fact]
        public void Locate_and_world_mapping()
        {
            Assert.Equal("Z-BODY", FactoryLayout.Locate(0, 0).ZoneId);
            Assert.Equal("Z-PAINT", FactoryLayout.Locate(100, 25).ZoneId);
            Assert.Equal("Z-REPAIR", FactoryLayout.Locate(350, 50).ZoneId);
            Assert.Null(FactoryLayout.Locate(408, 25));
            Assert.Null(FactoryLayout.Locate(50, 60));
            Assert.Same(FactoryLayout.FindZone("Z-INSP"), FactoryLayout.FindZone("insp"));

            FactoryLayout.ToWorld(100, 25, 2, out float wx, out float wz);
            Assert.Equal(200, wx);
            Assert.Equal(-50, wz);
        }

        [Fact]
        public void Command_line_overrides_options()
        {
            var o = new TwinOptions();
            o.ApplyArgs(new[] { "FactoryTwin.exe", "-twinServer", "wss://mes.example.com/ws", "-twinMode", "DEMO", "-twinUser", "admin", "-twinPassword", "pw" });
            Assert.Equal("wss://mes.example.com/ws", o.ServerUrl);
            Assert.Equal(FeedMode.Demo, o.Mode);
            Assert.Equal("admin", o.Username);
            Assert.Equal("pw", o.Password);

            o.ApplyArgs(new[] { "-twinMode", "nonsense", "-twinServer" });
            Assert.Equal(FeedMode.Demo, o.Mode);
            Assert.Equal("wss://mes.example.com/ws", o.ServerUrl);
        }

        [Fact]
        public void Camera_view_is_parsed_from_command_line()
        {
            var o = new TwinOptions();
            o.ApplyArgs(new[] { "-twinView", "300, 0.5,-35,-20,32,120" });
            Assert.Equal(new[] { 300f, 0.5f, -35f, -20f, 32f, 120f }, o.View);

            o.ApplyArgs(new[] { "-twinView", "1,2,3" });
            Assert.Equal(300f, o.View[0]);
            Assert.Null(TwinOptions.ParseView("1,2,3,4,5,0"));
            Assert.Null(TwinOptions.ParseView("1,2,x,4,5,6"));
        }

        [Fact]
        public void Camera_tour_warmup_is_parsed_from_command_line()
        {
            var o = new TwinOptions();
            Assert.True(o.TourWarmup < 0f);

            o.ApplyArgs(new[] { "-twinTour", "75.5" });
            Assert.Equal(75.5f, o.TourWarmup);

            o.ApplyArgs(new[] { "-twinTour", "-3" });
            o.ApplyArgs(new[] { "-twinTour", "abc" });
            Assert.Equal(75.5f, o.TourWarmup);
        }

        [Theory]
        [InlineData("ws://localhost:8080/ws", "http://localhost:8080")]
        [InlineData("wss://mes.example.com/ws/", "https://mes.example.com")]
        [InlineData("ws://10.0.0.5:8080/mes/ws", "http://10.0.0.5:8080/mes")]
        [InlineData("not a url", null)]
        public void Http_base_is_derived_from_websocket_url(string ws, string expected)
        {
            Assert.Equal(expected, TwinOptions.HttpBase(ws));
        }

        [Theory]
        [InlineData("ws://localhost:8080/ws", "ws://127.0.0.1:8080/ws")]
        [InlineData("ws://LOCALHOST:8080/mes/ws", "ws://127.0.0.1:8080/mes/ws")]
        [InlineData("wss://mes.example.com/ws", "wss://mes.example.com/ws")]
        [InlineData("not a url", "not a url")]
        public void Socket_url_avoids_dns_lookup_for_localhost(string ws, string expected)
        {
            Assert.Equal(expected, TwinOptions.SocketUrl(ws));
        }
    }
}
