using System.Text.Json;
using DotNut.ApiModels;
using PeterO.Cbor;

namespace DotNut.Tests.Unit;

public class UnknownKeysetTests
{
    private const string C = "0279be667ef9dcbbac55a06295ce870b07029bfcdb2dce28d959f2815b16f81798";
    private const string KnownId = "009a1f293253e41e";

    private static string ProofJson(ulong amount, string id) =>
        $$"""{ "amount": {{amount}}, "id": "{{id}}", "secret": "s{{amount}}", "C": "{{C}}" }""";

    [Fact]
    public void GetKeysetsResponse_SkipsUnknownKeysetIds()
    {
        var json = $$"""
            { "keysets": [
              { "id": "{{KnownId}}", "unit": "sat", "active": true },
              { "id": "02abcdef", "unit": "sat", "active": true }
            ] }
            """;

        var response = JsonSerializer.Deserialize<GetKeysetsResponse>(json)!;

        Assert.Equal(KnownId, Assert.Single(response.Keysets).Id.ToString());
    }

    [Fact]
    public void PaymentRequestPayload_SkipsProofsWithUnknownKeysetIds()
    {
        var json = $$"""
            { "id": "pay1", "mint": "https://mint.example", "unit": "sat",
              "proofs": [ {{ProofJson(1, KnownId)}}, {{ProofJson(2, "02abcdef")}} ] }
            """;

        var payload = JsonSerializer.Deserialize<PaymentRequestPayload>(json)!;

        Assert.Equal(1UL, Assert.Single(payload.Proofs).Amount);
    }

    [Fact]
    public void CaseInsensitiveOptions_SkipsUnknownKeysetIdsRegardlessOfCase()
    {
        var json = $$"""
            { "keysets": [
              { "id": "{{KnownId}}", "unit": "sat", "active": true },
              { "ID": "02abcdef", "unit": "sat", "active": true }
            ] }
            """;

        var response = JsonSerializer.Deserialize<GetKeysetsResponse>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        )!;

        Assert.Equal(KnownId, Assert.Single(response.Keysets).Id.ToString());
    }

    [Fact]
    public void TokenV3_SkipsProofsWithUnknownKeysetIds()
    {
        var json = $$"""
            { "token": [ { "mint": "https://mint.example",
              "proofs": [ {{ProofJson(1, KnownId)}}, {{ProofJson(2, "02abcdef")}} ] } ] }
            """;

        var token = JsonSerializer.Deserialize<CashuToken>(json)!;

        Assert.Equal(1UL, Assert.Single(token.Tokens[0].Proofs).Amount);
    }

    [Fact]
    public void TokenV4_SkipsProofSetsWithUnknownKeysetIds()
    {
        var token = new CashuToken
        {
            Unit = "sat",
            Tokens =
            [
                new CashuToken.Token(
                    "https://mint.example",
                    [
                        new Proof { Amount = 1, Id = new KeysetId(KnownId), Secret = new StringSecret("a"), C = new PubKey(C) },
                        new Proof { Amount = 2, Id = new KeysetId("00ffffffffffffff"), Secret = new StringSecret("b"), C = new PubKey(C) },
                    ]
                ),
            ],
        };
        var encoder = new CashuTokenV4Encoder();
        var cbor = encoder.ToCBORObject(token);
        cbor["t"][1]["i"] = CBORObject.FromObject(new byte[] { 0x02, 0xab, 0xcd, 0xef });

        var decoded = encoder.FromCBORObject(cbor);

        Assert.Equal(1UL, Assert.Single(decoded.Tokens[0].Proofs).Amount);
    }

    // NUT-00/02 v3 test vectors (cashubtc/nuts#443)
    private const string V3Id = "022546ab0a2dee9f79510f4e20a4e3d9e894a97361047c594902573a7e64f9d701";
    private const string V3Key =
        "8d0273f6bf31ed37c3b8d68083ec3d8e20b5f2cc170fa24b9b5be35b34ed013f9a921f1cad1644d4bdb14674247234c8049cd1dbb2d2c3581e54c088135fef36505a6823d61b859437bfc79b617030dc8b40e32bad1fa85b9c0f368af6d38d3c";
    private const string V3C =
        "a33dd4de26ea950060ae5c45bdc408d72aaf51ba9f4ccdeee4a040df067ca87c799a406fec88c2a328b75b290e27f7b6";
    private const string V3Token =
        "cashuBo2FtcWh0dHBzOi8vbWludC50ZXN0YXVjc2F0YXSBomFpSAIlRqsKLe6fYXCBpGFhCGFzeEIwMjQwYzE4NmYzZTE5ZjZmOGNkMDBkYjgxYzUyNjZkNWM3NGRkY2E0OGZmODQ4ZWZkMGUzZTEyNWIyODQ2ZjMwZDlhY1gwoz3U3ibqlQBgrlxFvcQI1yqvUbqfTM3u5KBA3wZ8qHx5mkBv7IjCoyi3WykOJ_e2YnNpoWFrWCCTDIitnchTHBR4YtTvnAmBIA_x9RDAqeHAJNtyWh1Wxg";

    private static readonly string V2Id = "01" + new string('a', 64);

    private static string V3ProofJson =>
        $$"""{ "amount": 8, "id": "{{V3Id}}", "secret": "s", "C": "{{V3C}}" }""";

    [Fact]
    public void GetKeysResponse_SkipsV3Keysets()
    {
        var json = $$"""
            { "keysets": [
              { "id": "{{V3Id}}", "unit": "sat", "active": true, "keys": { "1": "{{V3Key}}" } },
              { "id": "{{V2Id}}", "unit": "sat", "active": true, "keys": { "1": "{{C}}" } }
            ] }
            """;

        var response = JsonSerializer.Deserialize<GetKeysResponse>(json)!;

        Assert.Equal(V2Id, Assert.Single(response.Keysets).Id.ToString());
    }

    [Theory]
    [InlineData(V3Id)]
    [InlineData("022546ab0a2dee9f")]
    [InlineData("ff2546ab0a2dee9f79510f4e20a4e3d9e894a97361047c594902573a7e64f9d701")]
    public void GetKeysetsResponse_SkipsUnsupportedVersions(string id)
    {
        var json = $$"""
            { "keysets": [
              { "id": "{{id}}", "unit": "sat", "active": true },
              { "id": "{{V2Id}}", "unit": "sat", "active": true }
            ] }
            """;

        var response = JsonSerializer.Deserialize<GetKeysetsResponse>(json)!;

        Assert.Equal(V2Id, Assert.Single(response.Keysets).Id.ToString());
    }

    [Theory]
    [InlineData(KnownId)]
    [InlineData("01aaaaaaaaaaaaaa")]
    [InlineData("I2yN+iRYfkzT")]
    [InlineData("02yN+iRYfkzT")]
    public void GetKeysetsResponse_KeepsSupportedIds(string id)
    {
        var json = $$"""{ "keysets": [ { "id": "{{id}}", "unit": "sat", "active": true } ] }""";

        var response = JsonSerializer.Deserialize<GetKeysetsResponse>(json)!;

        Assert.Equal(id, Assert.Single(response.Keysets).Id.ToString());
    }

    [Fact]
    public void PaymentRequestPayload_SkipsV3Proofs()
    {
        var json = $$"""
            { "id": "pay1", "mint": "https://mint.example", "unit": "sat",
              "proofs": [ {{V3ProofJson}}, {{ProofJson(1, V2Id)}} ] }
            """;

        var payload = JsonSerializer.Deserialize<PaymentRequestPayload>(json)!;

        Assert.Equal(1UL, Assert.Single(payload.Proofs).Amount);
    }

    [Fact]
    public void TokenV3_SkipsV3Proofs()
    {
        var json = $$"""
            { "token": [ { "mint": "https://mint.example",
              "proofs": [ {{V3ProofJson}}, {{ProofJson(1, V2Id)}} ] } ] }
            """;

        var token = JsonSerializer.Deserialize<CashuToken>(json)!;

        Assert.Equal(1UL, Assert.Single(token.Tokens[0].Proofs).Amount);
    }

    [Fact]
    public void TokenV4_SkipsV3Proofs()
    {
        var v3 = CBORObject.DecodeFromBytes(Base64UrlSafe.Decode(V3Token["cashuB".Length..]));
        var encoder = new CashuTokenV4Encoder();
        var mixed = encoder.ToCBORObject(
            new CashuToken
            {
                Unit = "sat",
                Tokens =
                [
                    new CashuToken.Token(
                        "https://mint.example",
                        [new Proof { Amount = 1, Id = new KeysetId(V2Id), Secret = new StringSecret("a"), C = new PubKey(C) }]
                    ),
                ],
            }
        );
        mixed["t"].Add(v3["t"][0]);

        var decoded = encoder.FromCBORObject(mixed);

        Assert.Equal(1UL, Assert.Single(decoded.Tokens[0].Proofs).Amount);
    }

    [Fact]
    public void TokenV4_WithOnlyV3ProofsDecodesEmpty()
    {
        var decoded = CashuTokenHelper.Decode(V3Token, out _);

        Assert.Empty(decoded.Tokens[0].Proofs);
    }
}
