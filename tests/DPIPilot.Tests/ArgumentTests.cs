using DPIPilot.Core.Options;

namespace DPIPilot.Tests;

public class ArgumentTests
{
    [Theory]
    [InlineData("-5")]
    [InlineData("-9 --dns-addr 77.88.8.8 --dns-port 1253 --dnsv6-addr 2a02:6b8::feed:0ff --dnsv6-port 1253")]
    [InlineData("-5 --set-ttl 5")]
    [InlineData("-p -q -r -s -m -f 2 -k 2 -n -e 40 -a -w")]
    [InlineData("--port 8080 --port 8443 --ip-id 1 --ip-id 2")]
    [InlineData("-9 --frag-by-sni --wrong-seq --wrong-chksum --native-frag --reverse-frag")]
    [InlineData("--auto-ttl=1-4-10 --min-ttl 3 --max-payload=1200")]
    [InlineData("--auto-ttl --max-payload")]
    [InlineData("--fake-from-hex 1603 --fake-with-sni www.w3.org --fake-gen 5 --fake-resend 2")]
    [InlineData("--blacklist C:\\x\\list.txt --allow-no-sni --dns-verb")]
    public void Parse_then_build_round_trips(string cmd)
    {
        var args = ArgumentParser.Tokenize(cmd);
        var built = ArgumentBuilder.Build(ArgumentParser.Parse(args));
        // Kurucu kanonik sıraya dizer: aynı argüman kümesi, ve ikinci tur değişmez (idempotent).
        Assert.Equal(args.Order(), built.Order());
        Assert.Equal(built, ArgumentBuilder.Build(ArgumentParser.Parse(built)));
    }

    [Fact]
    public void Attached_short_values_and_combined_flags_are_parsed()
    {
        var o = ArgumentParser.Parse(["-5", "-e1", "-pq"]);
        Assert.Equal(5, o.Mode);
        Assert.Equal(1, o.HttpsFragment);
        Assert.True(o.BlockPassiveDpi);
        Assert.True(o.BlockQuic);
    }

    [Fact]
    public void Optional_value_as_separate_argument_is_accepted()
    {
        var o = ArgumentParser.Parse(["--max-payload", "900", "--auto-ttl", "2-5-12"]);
        Assert.Equal(900, o.MaxPayloadValue);
        Assert.Equal("2-5-12", o.AutoTtlValue);
    }

    [Fact]
    public void Mode_is_always_emitted_first_so_later_flags_override_it()
    {
        var o = new GoodbyeDpiOptions { HttpsFragment = 1, Mode = 5 };
        Assert.Equal(["-5", "-e", "1"], ArgumentBuilder.Build(o));
    }

    [Fact]
    public void Command_line_with_exe_name_and_quotes_is_tokenized()
    {
        var t = ArgumentParser.Tokenize("start \"\" goodbyedpi.exe -9 --blacklist \"C:\\My Lists\\a.txt\"".Replace("start \"\" ", ""));
        Assert.Equal(["-9", "--blacklist", "C:\\My Lists\\a.txt"], t);
    }

    [Theory]
    [InlineData("-0")]
    [InlineData("-x")]
    [InlineData("--unknown")]
    [InlineData("-e")]
    [InlineData("--set-ttl abc")]
    [InlineData("stray")]
    public void Invalid_input_throws(string cmd) =>
        Assert.Throws<ArgumentParseException>(() => ArgumentParser.Parse(ArgumentParser.Tokenize(cmd)));

    [Theory]
    [InlineData("--set-ttl 0", "--set-ttl")]
    [InlineData("--set-ttl 300", "--set-ttl")]
    [InlineData("--dns-addr 999.1.1.1", "--dns-addr")]
    [InlineData("--dns-addr ::1", "--dns-addr")]
    [InlineData("--dnsv6-addr 1.1.1.1", "--dnsv6-addr")]
    [InlineData("--dns-port 1253", "--dns-port")]
    [InlineData("--fake-gen 31", "--fake-gen")]
    [InlineData("--fake-from-hex 123", "--fake-from-hex")]
    [InlineData("--fake-from-hex zz", "--fake-from-hex")]
    [InlineData("--fake-with-sni not_a_domain", "--fake-with-sni")]
    [InlineData("--auto-ttl=1-4", "--auto-ttl")]
    [InlineData("--set-ttl 5 --auto-ttl", "--set-ttl")]
    [InlineData("--allow-no-sni", "--allow-no-sni")]
    [InlineData("--port 70000", "--port")]
    [InlineData("-e 0", "-e")]
    public void Validator_rejects_bad_values(string cmd, string expectedMention)
    {
        var errors = OptionsValidator.Validate(ArgumentParser.ParseCommandLine(cmd));
        Assert.Contains(errors, e => e.Contains(expectedMention, StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_accepts_community_turkey_profile()
    {
        var o = ArgumentParser.ParseCommandLine("goodbyedpi.exe -5 --set-ttl 5 --dns-addr 77.88.8.8 --dns-port 1253 --dnsv6-addr 2a02:6b8::feed:0ff --dnsv6-port 1253");
        Assert.Empty(OptionsValidator.Validate(o));
        Assert.True(o.HasDnsRedirect);
    }

    [Fact]
    public void Aggressiveness_orders_profiles_sensibly()
    {
        int A(string c) => ArgumentBuilder.Aggressiveness(ArgumentParser.ParseCommandLine(c));
        Assert.True(A("-5") < A("-5 --set-ttl 5"));
        Assert.True(A("-4") < A("-9"));
        Assert.True(A("-9") < A("-9 --dns-addr 77.88.8.8 --dns-port 1253"));
    }
}
