using System.Net;
using BookStore.Api.Security;
using BookStore.Application.Payments;
using BookStore.Domain.Common;
using BookStore.Domain.Orders;
using BookStore.Infrastructure.VnPay;
using FluentAssertions;

namespace BookStore.UnitTests.Payments;

public class ClientIpTests
{
    [Fact]
    public void Normalize_Null_FallsBackToIpv4Loopback() =>
        ClientIp.Normalize(null).Should().Be("127.0.0.1");

    [Fact]
    public void Normalize_Ipv6Loopback_FallsBackToIpv4Loopback() =>
        ClientIp.Normalize(IPAddress.IPv6Loopback).Should().Be("127.0.0.1");

    [Fact]
    public void Normalize_Ipv4MappedIpv6_ReturnsPlainIpv4() =>
        ClientIp.Normalize(IPAddress.Parse("::ffff:13.160.92.202")).Should().Be("13.160.92.202");

    [Fact]
    public void Normalize_Ipv4_ReturnsAsIs() =>
        ClientIp.Normalize(IPAddress.Parse("13.160.92.202")).Should().Be("13.160.92.202");

    [Fact]
    public void Normalize_PublicIpv6_ReturnsIpv6WithinLengthLimit() =>
        ClientIp.Normalize(IPAddress.Parse("2001:db8::1")).Should().Be("2001:db8::1");
}
