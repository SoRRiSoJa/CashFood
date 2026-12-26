using System.Net;
using System.Text;

namespace CashFood.Tests.Dados;

/// <summary>Responde no lugar do serviço de CEP. Nenhum teste sai para a internet.</summary>
public sealed class CepFalso : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requisicao, CancellationToken ct) => Task.FromResult(requisicao.RequestUri!.AbsolutePath switch
    {
        "/json/19010000" => Json(HttpStatusCode.OK, """{"cep":"19010000","address":"Rua de Teste","district":"Centro","city":"Presidente Prudente","state":"SP","lat":"-22.1256","lng":"-51.3889"}"""),
        "/json/19020000" => throw new HttpRequestException("serviço fora do ar"),
        _ => Json(HttpStatusCode.NotFound, """{"code":"not_found","message":"O CEP não foi encontrado"}""")
    });

    private static HttpResponseMessage Json(HttpStatusCode status, string corpo) => new(status) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
}
