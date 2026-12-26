using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using CashFood.Application.Cadastros;
using CashFood.Application.Comum;
using CashFood.Application.Financeiro;
using CashFood.Application.Notas;
using CashFood.Domain.Comum;
using CashFood.Tests.Dados;

namespace CashFood.Tests.Integracao;

/// <summary>SEFAZ, simulada no transporte, e conciliação bancária.</summary>
[Collection("api")]
public sealed class IntegracoesTests(ApiFixture api)
{
    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;
    private static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "America/Sao_Paulo"));
    private HttpClient Http => api.Admin;

    // ------------------------------------------------------------ SEFAZ
    private async Task<string> PrepararSefazAsync()
    {
        api.Sefaz.ForaDoAr = api.Sefaz.ConsumoIndevido = false;
        var cnpj = NfeExemplo.Cnpj();
        await api.SqlAsync<int>($"update parametros_sistema set cnpj = '{cnpj}' returning 1");
        await api.SqlAsync<long>("with a as (delete from sefaz_consulta_chave), b as (update sefaz_sincronia set documento = null, ult_nsu = 0, proxima_consulta = now(), bloqueado_ate = null) select count(*) from sefaz_sincronia");
        using var r = await Http.EnviarArquivoAsync(Put, "sefaz/certificado", CertificadoExemplo.Pfx(cnpj), "senha", CertificadoExemplo.Senha);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return cnpj;
    }

    private string Emitir(string nome, bool naFila = true)
    {
        var (chave, xml) = NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("A1", "Refrigerante", "UN", 10, 3));
        return api.Sefaz.Emitir(xml, chave, 30, nome, naFila);
    }

    private Task<Pagina<NotaDestinada>> NotasAsync(string busca, bool todas = false) => Http.ObterAsync<Pagina<NotaDestinada>>($"sefaz/notas?busca={Uri.EscapeDataString(busca)}&todas={todas}");
    private Task LiberarAsync() => api.SqlAsync<int>("update sefaz_sincronia set proxima_consulta = now() returning 1");

    [Fact]
    public async Task Certificado_so_do_administrador_do_cnpj_da_casa_e_cifrado()
    {
        await PrepararSefazAsync();
        using var gerente = await api.CriarUsuarioAsync(NivelAcesso.GERENTE);
        Assert.Equal(HttpStatusCode.Forbidden, (await gerente.EnviarArquivoAsync(Put, "sefaz/certificado", [1])).StatusCode);
        Assert.True((await gerente.ObterAsync<SituacaoSefaz>("sefaz")).TemCertificado);

        Assert.Equal("cnpj_divergente", await Http.EnviarArquivoAsync(Put, "sefaz/certificado", CertificadoExemplo.Pfx(NfeExemplo.Cnpj()), "senha", CertificadoExemplo.Senha).ErroAsync());
        Assert.Equal("certificado_invalido", await Http.EnviarArquivoAsync(Put, "sefaz/certificado", CertificadoExemplo.Pfx(NfeExemplo.Cnpj()), "senha", "errada").ErroAsync());
        Assert.Equal(0, await api.SqlAsync<int>($"select position(convert_to('{CertificadoExemplo.Senha}', 'UTF8') in conteudo) from certificado_digital"));

        await Http.EnviarAsync<Nada>(Delete, "sefaz/certificado");
        Assert.Equal("sem_certificado", await Http.ChamarAsync(Post, "sefaz/sincronizar").ErroAsync());
    }

    [Fact]
    public async Task Fila_e_lida_em_lotes_achada_pelo_numero_e_respeita_uma_consulta_por_hora()
    {
        await PrepararSefazAsync();
        var chaves = Enumerable.Range(0, 60).Select(_ => Emitir("Distribuidora da Fila")).ToList();
        Assert.True(await Http.EnviarAsync<int>(Post, "sefaz/sincronizar") >= 60);

        var numero = chaves[55][25..34].TrimStart('0');
        var nota = Assert.Single((await NotasAsync(numero)).Itens);
        Assert.Equal((chaves[55], "Distribuidora da Fila", 30m, false), (nota.ChaveAcesso, nota.Emitente, nota.ValorTotal, nota.TemXml));
        Assert.Equal("aguardar_sefaz", await Http.ChamarAsync(Post, "sefaz/sincronizar").ErroAsync());

        // O cancelamento chega depois e tira a nota da lista de entrada.
        api.Sefaz.Cancelar(chaves[55]);
        await LiberarAsync();
        Assert.Equal(1, await Http.EnviarAsync<int>(Post, "sefaz/sincronizar"));
        Assert.Empty((await NotasAsync(numero)).Itens);
        Assert.Equal(SituacaoNfe.CANCELADA, Assert.Single((await NotasAsync(numero, todas: true)).Itens).Situacao);
        Assert.Equal("nfe_cancelada", await Http.ChamarAsync(Post, $"sefaz/notas/{chaves[55]}/baixar?ciencia=true").ErroAsync());
    }

    [Fact]
    public async Task Xml_so_vem_depois_da_ciencia_assinada_e_segue_para_a_conferencia()
    {
        await PrepararSefazAsync();
        var chave = Emitir("Fornecedor da Chave", naFila: false);

        var antes = await Http.EnviarAsync<NotaBaixada>(Post, $"sefaz/notas/{chave}/baixar");
        Assert.Null(antes.ImportacaoId);
        Assert.Null(antes.Nota!.CienciaEm);

        var depois = await Http.EnviarAsync<NotaBaixada>(Post, $"sefaz/notas/{chave}/baixar?ciencia=true");
        var previa = await Http.ObterAsync<PreviaImportacao>($"notas/importacoes/{depois.ImportacaoId}");
        Assert.Equal(chave, previa.Nota.Chave);

        // De novo: volta para a mesma conferência, sem gastar consulta.
        var consultas = api.Sefaz.Pedidos.Count;
        Assert.Equal(depois.ImportacaoId, (await Http.EnviarAsync<NotaBaixada>(Post, $"sefaz/notas/{chave}/baixar")).ImportacaoId);
        Assert.Equal(consultas, api.Sefaz.Pedidos.Count);
    }

    [Fact]
    public async Task Chave_invalida_inexistente_e_limite_por_hora()
    {
        await PrepararSefazAsync();
        Assert.Equal("chave_invalida", await Http.ChamarAsync(Post, "sefaz/notas/123/baixar").ErroAsync());
        var (desconhecida, _) = NfeExemplo.Gerar(NfeExemplo.Cnpj(), new ItemExemplo("A1", "X", "UN", 1, 1));
        for (var i = 0; i < 18; i++) Assert.Equal("sefaz_217", await Http.ChamarAsync(Post, $"sefaz/notas/{desconhecida}/baixar").ErroAsync());
        Assert.Equal("aguardar_sefaz", await Http.ChamarAsync(Post, $"sefaz/notas/{desconhecida}/baixar").ErroAsync());
    }

    [Fact]
    public async Task Consumo_indevido_bloqueia_e_queda_da_sefaz_permite_tentar_logo()
    {
        await PrepararSefazAsync();
        var chave = Emitir("Fornecedor");
        api.Sefaz.ForaDoAr = true;
        Assert.Equal("sefaz_indisponivel", await Http.ChamarAsync(Post, "sefaz/sincronizar").ErroAsync());
        Assert.True((await Http.ObterAsync<SituacaoSefaz>("sefaz")).Sincronia.ProximaConsulta.ToUniversalTime() < DateTime.UtcNow.AddMinutes(10));

        api.Sefaz.ForaDoAr = false;
        api.Sefaz.ConsumoIndevido = true;
        await LiberarAsync();
        Assert.Equal("sefaz_656", await Http.ChamarAsync(Post, "sefaz/sincronizar").ErroAsync());
        var consultas = api.Sefaz.Pedidos.Count;
        Assert.Equal("aguardar_sefaz", await Http.ChamarAsync(Post, $"sefaz/notas/{chave}/baixar").ErroAsync());
        Assert.Equal("aguardar_sefaz", await Http.ChamarAsync(Post, "sefaz/sincronizar").ErroAsync());
        Assert.Equal(consultas, api.Sefaz.Pedidos.Count);
        api.Sefaz.ConsumoIndevido = false;
    }

    // ------------------------------------------------------------ conciliação
    private static string V(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static byte[] Ofx(string conta, decimal? saldo, params (DateOnly Data, decimal Valor, string Memo)[] linhas) => Encoding.UTF8.GetBytes(
        $"<OFX><BANKACCTFROM><ACCTID>{conta}</BANKACCTFROM><BANKTRANLIST><DTEND>{Hoje:yyyyMMdd}{string.Concat(linhas.Select((l, i) => $"<STMTTRN><DTPOSTED>{l.Data:yyyyMMdd}<TRNAMT>{V(l.Valor)}<FITID>{l.Data:MMdd}{i}<MEMO>{l.Memo}</STMTTRN>"))}</BANKTRANLIST>"
        + (saldo is { } s ? $"<LEDGERBAL><BALAMT>{V(s)}<DTASOF>{Hoje:yyyyMMdd}</LEDGERBAL>" : "") + "</OFX>");

    private async Task<(long Conta, string Numero, long Meio)> NovaContaAsync()
    {
        var numero = Random.Shared.Next(100_000, 999_999).ToString(CultureInfo.InvariantCulture);
        var conta = await Http.EnviarAsync<long>(Post, "contas-correntes", new SalvarContaCorrente(null, $"Banco {Guid.NewGuid():N}"[..20], "1", numero, null, false, 0));
        var meio = await Http.EnviarAsync<long>(Post, "meios-pagamento", new SalvarMeioPagamento(null, $"Pix {Guid.NewGuid():N}"[..20], TipoMeioPagamento.PIX, 0, 1, 0, conta));
        return (conta, numero, meio);
    }

    private Task LancarAsync(TipoTitulo tipo, long meio, string nome, decimal valor, DateOnly? vencimento = null) =>
        Http.EnviarAsync<int>(Post, "titulos", new LancarTitulo(tipo, meio, nome, "Teste", null, vencimento ?? Hoje, valor, 0, 0));
    private async Task<TituloDto> TituloAsync(TipoTitulo tipo, string nome) => (await Http.ObterAsync<ListaTitulos>($"titulos?tipo={tipo}&busca={nome}")).Pagina.Itens.Single();
    private async Task<ResultadoImportacao> ImportarAsync(long conta, byte[] ofx)
    {
        using var r = await Http.EnviarArquivoAsync(Post, "conciliacao/extratos", ofx, "contaId", $"{conta}");
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<ResultadoImportacao>(ApiFixture.Json))!;
    }
    private Task<PainelConciliacao> PainelAsync(long conta, StatusExtrato status = StatusExtrato.PENDENTE) => Http.ObterAsync<PainelConciliacao>($"conciliacao?contaId={conta}&status={status}");

    [Fact]
    public async Task Extrato_sugere_quita_na_data_do_banco_e_confere_o_saldo()
    {
        var (conta, numero, meio) = await NovaContaAsync();
        var (fornecedor, cliente) = ($"F{Guid.NewGuid():N}"[..14], $"C{Guid.NewGuid():N}"[..14]);
        await LancarAsync(TipoTitulo.PAGAR, meio, fornecedor, 80);
        await LancarAsync(TipoTitulo.RECEBER, meio, cliente, 200);
        var ofx = Ofx(numero, 107.50m, (Hoje, -80, "PAGTO"), (Hoje, 200, "PIX RECEBIDO"), (Hoje, -12.50m, "TARIFA MENSAL"));
        Assert.Equal((3, 0), (await ImportarAsync(conta, ofx)) is var r ? (r.Novos, r.Repetidos) : default);
        Assert.Equal((0, 3), (await ImportarAsync(conta, ofx)) is var r2 ? (r2.Novos, r2.Repetidos) : default);

        var painel = await PainelAsync(conta);
        var sugeridas = painel.Linhas.Where(l => l.Titulos.Count > 0).ToList();
        Assert.Equal((3, 2, 0m), (painel.Pendentes, sugeridas.Count, painel.Ultima!.SaldoSistema!.Value));
        Assert.Equal(2, await Http.EnviarAsync<int>(Post, "conciliacao", new Conciliar([.. sugeridas.Select(l => new ItemConciliacao(l.Linha.Id, [l.Titulos[0].TituloId]))])));
        Assert.Equal((StatusTitulo.QUITADO, (DateOnly?)Hoje, (decimal?)80), await TituloAsync(TipoTitulo.PAGAR, fornecedor) is var t ? (t.Status, t.DataPagamento, t.ValorPago) : default);

        // A tarifa não estava no sistema: cria já paga, e os saldos passam a bater.
        var tarifa = painel.Linhas.Single(l => l.Titulos.Count == 0).Linha.Id;
        await Http.EnviarAsync<Nada>(Post, $"conciliacao/{tarifa}/lancar", new LancarDoExtrato(tarifa, meio, "Banco", "Tarifa mensal"));
        painel = await PainelAsync(conta, StatusExtrato.CONCILIADO);
        Assert.Equal((0, 3, painel.Ultima!.Saldo), (painel.Pendentes, painel.Conciliados, painel.Ultima.SaldoSistema));
    }

    [Fact]
    public async Task Desfazer_reabre_o_que_quitou_e_apaga_o_que_criou()
    {
        var (conta, numero, meio) = await NovaContaAsync();
        var nome = $"F{Guid.NewGuid():N}"[..14];
        await LancarAsync(TipoTitulo.PAGAR, meio, nome, 100);
        await ImportarAsync(conta, Ofx(numero, null, (Hoje, -103, "BOLETO COM JUROS"), (Hoje, -5, "TARIFA")));
        var linhas = (await PainelAsync(conta)).Linhas;
        Assert.All(linhas, l => Assert.Empty(l.Titulos));
        var (boleto, tarifa) = (linhas.Single(l => l.Linha.Valor == -103).Linha.Id, linhas.Single(l => l.Linha.Valor == -5).Linha.Id);
        var titulo = Assert.Single((await Http.ObterAsync<DetalheConciliacao>($"conciliacao/{boleto}")).Candidatos).TituloId;

        Assert.Equal("valor_divergente", await Http.ChamarAsync(Post, "conciliacao", new Conciliar([new(boleto, [titulo])])).ErroAsync());
        await Http.EnviarAsync<int>(Post, "conciliacao", new Conciliar([new(boleto, [titulo])], AceitarDiferenca: true));
        Assert.Equal((3m, (decimal?)103), await TituloAsync(TipoTitulo.PAGAR, nome) is var t ? (t.Acrescimo, t.ValorPago) : default);
        Assert.Equal("titulo_conciliado", await Http.ChamarAsync(Post, "conciliacao", new Conciliar([new(tarifa, [titulo])], true)).ErroAsync());

        await Http.EnviarAsync<Nada>(Post, $"conciliacao/{boleto}/desfazer");
        Assert.Equal((StatusTitulo.ABERTO, 0m, null), await TituloAsync(TipoTitulo.PAGAR, nome) is var a ? (a.Status, a.Acrescimo, a.ValorPago) : default);

        await Http.EnviarAsync<Nada>(Post, $"conciliacao/{tarifa}/lancar", new LancarDoExtrato(tarifa, meio, $"{nome}X", "Tarifa"));
        await Http.EnviarAsync<Nada>(Post, $"conciliacao/{tarifa}/desfazer");
        Assert.Empty((await Http.ObterAsync<ListaTitulos>($"titulos?tipo=PAGAR&busca={nome}X")).Pagina.Itens);

        await Http.EnviarAsync<Nada>(Post, $"conciliacao/{tarifa}/ignorar");
        Assert.Equal((1, 0, 1), await PainelAsync(conta) is var p ? (p.Pendentes, p.Conciliados, p.Ignorados) : default);
    }

    [Fact]
    public async Task Recusa_extrato_de_outra_conta_e_titulo_errado()
    {
        var (conta, numero, meio) = await NovaContaAsync();
        var (_, _, outroMeio) = await NovaContaAsync();
        // Muda o último dígito: um número curto e fixo às vezes coincidia com o fim do sorteado.
        var outra = $"{numero[..^1]}{(numero[^1] == '9' ? '0' : (char)(numero[^1] + 1))}";
        Assert.Equal("conta_divergente", await Http.EnviarArquivoAsync(Post, "conciliacao/extratos", Ofx(outra, null, (Hoje, 1, "X")), "contaId", $"{conta}").ErroAsync());
        Assert.Equal("ofx_invalido", await Http.EnviarArquivoAsync(Post, "conciliacao/extratos", [1, 2], "contaId", $"{conta}").ErroAsync());
        var caixa = (await Http.ObterAsync<List<ContaCorrenteDto>>("contas-correntes")).First(c => c.ContaCaixa).Id;
        Assert.Equal("conta_caixa", await Http.EnviarArquivoAsync(Post, "conciliacao/extratos", Ofx("77", null, (Hoje, 1, "X")), "contaId", $"{caixa}").ErroAsync());

        await ImportarAsync(conta, Ofx(numero, null, (Hoje, 50, "PIX")));
        var linha = (await PainelAsync(conta)).Linhas.Single().Linha.Id;
        var (a, b) = ($"A{Guid.NewGuid():N}"[..14], $"B{Guid.NewGuid():N}"[..14]);
        await LancarAsync(TipoTitulo.PAGAR, meio, a, 50);
        await LancarAsync(TipoTitulo.RECEBER, outroMeio, b, 50);
        Assert.Equal("tipo_divergente", await Http.ChamarAsync(Post, "conciliacao", new Conciliar([new(linha, [(await TituloAsync(TipoTitulo.PAGAR, a)).Id])])).ErroAsync());
        Assert.Equal("conta_divergente", await Http.ChamarAsync(Post, "conciliacao", new Conciliar([new(linha, [(await TituloAsync(TipoTitulo.RECEBER, b)).Id])])).ErroAsync());
    }

    [Fact]
    public async Task Conciliacoes_simultaneas_da_mesma_linha_valem_uma_vez()
    {
        var (conta, numero, meio) = await NovaContaAsync();
        await LancarAsync(TipoTitulo.RECEBER, meio, $"C{Guid.NewGuid():N}"[..14], 40);
        await ImportarAsync(conta, Ofx(numero, null, (Hoje, 40, "PIX")));
        var l = (await PainelAsync(conta)).Linhas.Single();
        var respostas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Http.ChamarAsync(Post, "conciliacao", new Conciliar([new(l.Linha.Id, [l.Titulos[0].TituloId])]))));
        Assert.Single(respostas, r => r.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Atendente_nao_acessa_sefaz_nem_conciliacao()
    {
        using var atendente = await api.CriarUsuarioAsync(NivelAcesso.ATENDENTE);
        foreach (var caminho in (string[])["sefaz", "sefaz/notas", "conciliacao?contaId=1"])
            Assert.Equal(HttpStatusCode.Forbidden, (await atendente.ChamarAsync(Get, caminho)).StatusCode);
    }
}
