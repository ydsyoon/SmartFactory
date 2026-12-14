using System.Collections.Generic;
using SmartFactory.Twin.Core;
using Xunit;

namespace TwinCore.Tests
{
    public class StompFrameTests
    {
        [Fact]
        public void Parses_message_frame_with_escaped_headers_and_json_body()
        {
            string raw = "MESSAGE\ndestination:/topic/locations\nsubscription:sub-0\nmessage-id:a\\cb\ncontent-type:application/json\n\n"
                         + "{\"tagId\":\"TAG-1\"}\0";

            Assert.True(StompFrame.TryParse(raw, out var f));
            Assert.Equal("MESSAGE", f.Command);
            Assert.Equal("sub-0", f.Header("subscription"));
            Assert.Equal("a:b", f.Header("message-id"));
            Assert.Equal("{\"tagId\":\"TAG-1\"}", f.Body);
        }

        [Fact]
        public void Parses_crlf_frames_and_ignores_leading_heartbeat_newlines()
        {
            Assert.True(StompFrame.TryParse("\n\r\nCONNECTED\r\nversion:1.2\r\nheart-beat:0,0\r\n\r\n\0", out var f));
            Assert.Equal("CONNECTED", f.Command);
            Assert.Equal("1.2", f.Header("version"));
            Assert.Equal("", f.Body);
        }

        [Fact]
        public void Heartbeat_only_message_is_not_a_frame()
        {
            Assert.False(StompFrame.TryParse("\n", out _));
            Assert.False(StompFrame.TryParse("", out _));
        }

        [Fact]
        public void First_repeated_header_wins()
        {
            Assert.True(StompFrame.TryParse("MESSAGE\nfoo:1\nfoo:2\n\nx\0", out var f));
            Assert.Equal("1", f.Header("foo"));
        }

        [Fact]
        public void Encodes_subscribe_and_connect_frames()
        {
            Assert.Equal("SUBSCRIBE\nid:sub-0\ndestination:/topic/alarms\n\n\0", StompFrame.Subscribe("sub-0", "/topic/alarms"));
            Assert.Equal("CONNECT\naccept-version:1.2\nhost:localhost\nheart-beat:0,0\n\n\0", StompFrame.Connect("localhost"));
        }

        [Fact]
        public void Connect_carries_bearer_token_when_logged_in()
        {
            Assert.Equal("CONNECT\naccept-version:1.2\nhost:localhost\nheart-beat:0,0\nAuthorization:Bearer eyJ.abc.def\n\n\0",
                StompFrame.Connect("localhost", bearerToken: "eyJ.abc.def"));
            Assert.DoesNotContain("Authorization", StompFrame.Connect("localhost", bearerToken: ""));
        }

        [Fact]
        public void Encode_then_parse_round_trips_special_characters()
        {
            string raw = StompFrame.Encode("SEND", new[] { new KeyValuePair<string, string>("k", "a:b\\c\nd") }, "body");
            Assert.True(StompFrame.TryParse(raw, out var f));
            Assert.Equal("a:b\\c\nd", f.Header("k"));
            Assert.Equal("body", f.Body);
        }
    }
}
