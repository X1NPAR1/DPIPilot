using System.Net;
using System.Xml.Linq;
using DPIPilot.Probe;
using DPIPilot.Probe.Dns;
using DPIPilot.Startup;

namespace DPIPilot.Tests;

public class MiscTests
{
    [Fact]
    public void Dns_query_is_well_formed_and_response_parses()
    {
        var q = DnsClient.BuildQuery("discord.com", 0xBEEF);
        Assert.Equal(0xBE, q[0]);
        Assert.Equal(7, q[12]);                                   // "discord" uzunluğu
        // Yanıt: başlık + soru (sıkıştırmasız) + 1 A kaydı (sıkıştırılmış ad)
        var resp = q.ToList();
        resp[2] = 0x81; resp[3] = 0x80; resp[7] = 1;              // QR, RA, ANCOUNT=1
        resp.AddRange([0xC0, 0x0C, 0, 1, 0, 1, 0, 0, 0, 60, 0, 4, 162, 159, 128, 233]);
        var a = DnsClient.Parse([.. resp], "test");
        Assert.Equal(DnsStatus.Ok, a.Status);
        Assert.Equal(IPAddress.Parse("162.159.128.233"), a.Addresses.Single());

        resp[3] = 0x83;                                           // NXDOMAIN
        Assert.Equal(DnsStatus.NxDomain, DnsClient.Parse([.. resp], "test").Status);
    }

    [Theory]
    [InlineData("10.0.0.1", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("192.168.1.1", true)]
    [InlineData("172.20.0.1", true)]
    [InlineData("100.64.1.1", true)]
    [InlineData("162.159.128.233", false)]
    [InlineData("195.175.254.2", false)]
    public void Bogon_detection(string ip, bool bogon) => Assert.Equal(bogon, DnsDiagnoser.IsBogon(IPAddress.Parse(ip)));

    [Fact]
    public void Isp_names_are_normalized_by_asn()
    {
        Assert.Equal("Superonline", IspDetector.Build("AS34984 Superonline Iletisim Hizmetleri A.S.", "Superonline Iletisim", "1.2.3.4").Name);
        Assert.Equal("Türk Telekom", IspDetector.Build("AS9121 Turk Telekomunikasyon", "TTNET", null).Name);
        Assert.Equal("Bilinmiyor", IspDetector.Build(null, null, null).Name);
    }

    [Fact]
    public void Startup_task_xml_is_valid_and_escaped()
    {
        var xml = StartupTask.BuildXml(@"C:\Users\a&b\Desktop\DPIPilot.exe", @"PC\kullanıcı");
        var doc = XDocument.Parse(xml);
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        Assert.Equal("\"C:\\Users\\a&b\\Desktop\\DPIPilot.exe\"", doc.Descendants(ns + "Command").Single().Value);
        Assert.Equal("HighestAvailable", doc.Descendants(ns + "RunLevel").Single().Value);
        Assert.Equal("--startup", doc.Descendants(ns + "Arguments").Single().Value);
    }
}
