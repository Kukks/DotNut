using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DotNut.Abstractions;
using DotNut.Api;
using DotNut.ApiModels;
using DotNut.NBitcoin.BIP39;

namespace DotNut.Tests;

public class Nut08Tests
{
    private static readonly KeysetId TestKeysetId = new("000f01df73ea149a");

    private static readonly Dictionary<ulong, PrivKey> MintKeys = Enumerable
        .Range(0, 8)
        .ToDictionary(i => 1UL << i, i => new PrivKey((i + 1).ToString("x64")));

    private static Keyset TestKeys()
    {
        var keys = new Keyset();
        foreach (var (amount, key) in MintKeys)
        {
            keys.Add(amount, key.Key.CreatePubKey());
        }
        return keys;
    }

    [Theory]
    [InlineData("bolt11")]
    [InlineData("bolt12")]
    public async Task Melt_SendsZeroAmountBlankOutputs_AndUnblindsChange(string method)
    {
        var mint = new FakeMint(changeAmounts: [4, 64]);
        var wallet = Wallet
            .Create()
            .WithMint(
                new CashuHttpClient(
                    new HttpClient(mint) { BaseAddress = new Uri("http://mint.test/") }
                )
            )
            .WithKeysetSync(false)
            .WithKeysets([
                new GetKeysetsResponse.KeysetItemResponse
                {
                    Id = TestKeysetId,
                    Unit = "sat",
                    Active = true,
                },
            ])
            .WithKeys([
                new GetKeysResponse.KeysetItemResponse
                {
                    Id = TestKeysetId,
                    Unit = "sat",
                    Keys = TestKeys(),
                },
            ]);
        var builder = wallet.CreateMeltQuote().WithUnit("sat").WithInvoice("invoice");

        var change =
            method == "bolt11"
                ? await (await builder.ProcessAsyncBolt11()).Melt([])
                : await (await builder.ProcessAsyncBolt12()).Melt([]);

        // fee_reserve 1000 -> 10 blank outputs
        Assert.Equal(Enumerable.Repeat(0UL, 10), mint.SentOutputAmounts);

        Assert.Equal([4UL, 64UL], change.Select(p => p.Amount));
        Assert.All(
            change,
            p =>
                Assert.Equal(
                    ((PubKey)Cashu.ComputeC_(p.Secret.ToCurve(), MintKeys[p.Amount])).ToString(),
                    p.C.ToString()
                )
        );
    }

    [Fact]
    public void CreateBlankOutputs_OnlyChangesTheAmount()
    {
        var mnemonic = new Mnemonic(
            "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about"
        );

        var blank = Utils.CreateBlankOutputs(1000, TestKeysetId, TestKeys(), mnemonic, 5);
        var ordinary = Utils.CreateOutputs(
            Enumerable.Repeat(1UL, 10),
            TestKeysetId,
            TestKeys(),
            mnemonic,
            5
        );

        Assert.All(blank, o => Assert.Equal(0UL, o.BlindedMessage.Amount));
        Assert.Equal(
            ordinary.Select(o => o.BlindedMessage.B_.ToString()),
            blank.Select(o => o.BlindedMessage.B_.ToString())
        );
    }

    [Fact]
    public void CreateOutputs_StillRejectsZeroAmount()
    {
        Assert.Throws<ArgumentException>(() =>
            Utils.CreateOutputs([0UL], TestKeysetId, TestKeys())
        );
    }

    /// Answers the melt quote, then signs the leading blank outputs with the given amounts.
    private class FakeMint(ulong[] changeAmounts) : HttpMessageHandler
    {
        public List<ulong> SentOutputAmounts { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken ct
        )
        {
            object? change = null;
            if (!request.RequestUri!.AbsolutePath.Contains("/melt/quote/"))
            {
                var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
                var outputs = body["outputs"]!.AsArray();
                SentOutputAmounts = outputs.Select(o => o!["amount"]!.GetValue<ulong>()).ToList();
                change = changeAmounts.Zip(
                    outputs,
                    (amount, output) =>
                        new BlindSignature
                        {
                            Amount = amount,
                            Id = TestKeysetId,
                            C_ = Cashu.ComputeC_(
                                new PubKey(output!["B_"]!.GetValue<string>()),
                                MintKeys[amount]
                            ),
                        }
                );
            }

            var json = JsonSerializer.Serialize(
                new
                {
                    quote = "quote-id",
                    request = "invoice",
                    amount = 10,
                    unit = "sat",
                    fee_reserve = 1000,
                    state = change == null ? "UNPAID" : "PAID",
                    expiry = 0,
                    change,
                }
            );
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }
    }
}
