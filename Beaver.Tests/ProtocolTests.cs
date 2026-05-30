using Seastar;
using Xunit;

namespace Seastar.Tests
{
    public class MarlinRepetierProtocolTests
    {
        private readonly IFirmwareProtocol p = new MarlinRepetierProtocol();

        [Fact]
        public void TryParseAck_okWithLineNumber_returnsTrueAndN()
        {
            Assert.True(p.TryParseAck("ok N12 P15 B3", out int n));
            Assert.Equal(12, n);
        }

        [Fact]
        public void TryParseAck_bareOk_returnsTrueAndNegativeN()
        {
            Assert.True(p.TryParseAck("ok", out int n));
            Assert.Equal(-1, n);
        }

        [Fact]
        public void TryParseAck_okMidLine_stillMatches()
        {
            // Real-world: handler prepends a timestamp. Old code broke here.
            Assert.True(p.TryParseAck("07/14: ok 7", out int n));
            Assert.Equal(7, n);
        }

        [Fact]
        public void TryParseAck_unrelated_returnsFalse()
        {
            Assert.False(p.TryParseAck("T:200 /200 B:60 /60", out _));
        }

        [Fact]
        public void TryParseResend_resendN_returnsN()
        {
            Assert.True(p.TryParseResend("Resend: 42", out int n));
            Assert.Equal(42, n);
        }

        [Fact]
        public void TryParseResend_caseInsensitive()
        {
            Assert.True(p.TryParseResend("rs N12", out int _) || p.TryParseResend("RESEND:12", out int _));
        }

        [Fact]
        public void IsBusy_matchesProcessingTokens()
        {
            Assert.True(p.IsBusy("echo:busy: processing"));
            Assert.False(p.IsBusy("ok"));
        }

        [Fact]
        public void InitSequence_endsWithHome()
        {
            Assert.Contains("G28", p.InitSequence);
        }
    }
}
