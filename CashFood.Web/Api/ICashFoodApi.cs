using System.Text.Json;
using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Comum;
using CashFood.Application.Cozinha;
using CashFood.Application.Entregas;
using CashFood.Application.Estoque;
using CashFood.Application.Financeiro;
using CashFood.Application.Notas;
using CashFood.Application.Privacidade;
using CashFood.Application.Produtos;
using CashFood.Application.Relatorios;
using CashFood.Application.Seguranca;
using CashFood.Application.Vendas;
using CashFood.Domain.Comum;
using Refit;

namespace CashFood.Web.Api;

/// <summary>
/// Toda a API do CashFood, por área. O Refit gera a implementação na compilação.
/// Falha vira exceção (ver <see cref="ConfiguracaoApi"/>); em comandos, <see cref="Chamadas.Tentar{T}"/> a transforma em Resultado.
/// </summary>
public interface ICashFoodApi : ISegurancaApi, ICadastrosApi, IProdutosApi, IEstoqueApi, INotasApi, IFinanceiroApi, ISalaoApi, IEntregasApi, IPrivacidadeApi, IRelatoriosApi;

public interface ISegurancaApi
{
    [Post("/auth/login")] Task<SessaoDto> EntrarAsync([Body] Entrar comando, CancellationToken ct);
    [Get("/usuarios")] Task<IReadOnlyList<UsuarioDto>> UsuariosAsync(CancellationToken ct);
    [Post("/usuarios")] Task<long> CriarUsuarioAsync([Body] SalvarUsuario comando, CancellationToken ct);
    [Put("/usuarios/{id}")] Task<long> AlterarUsuarioAsync(long id, [Body] SalvarUsuario comando, CancellationToken ct);
}

public interface ICadastrosApi
{
    /// <param name="papel">clientes, fornecedores ou funcionarios.</param>
    [Get("/{papel}")] Task<Pagina<PessoaResumo>> PessoasAsync(string papel, string? busca, bool inativos, int pagina, int tamanho, CancellationToken ct);
    [Get("/{papel}/{id}")] Task<ParceiroDto> ParceiroAsync(string papel, long id, CancellationToken ct);
    [Post("/{papel}")] Task<long> CriarParceiroAsync(string papel, [Body] SalvarParceiro comando, CancellationToken ct);
    [Put("/{papel}/{id}")] Task<long> AlterarParceiroAsync(string papel, long id, [Body] SalvarParceiro comando, CancellationToken ct);
    [Get("/funcionarios/{id}")] Task<FuncionarioDto> FuncionarioAsync(long id, CancellationToken ct);
    [Post("/funcionarios")] Task<long> CriarFuncionarioAsync([Body] SalvarFuncionario comando, CancellationToken ct);
    [Put("/funcionarios/{id}")] Task<long> AlterarFuncionarioAsync(long id, [Body] SalvarFuncionario comando, CancellationToken ct);

    [Get("/estados")] Task<IReadOnlyList<EstadoDto>> EstadosAsync(CancellationToken ct);
    [Get("/estados/{uf}/cidades")] Task<IReadOnlyList<ItemLista>> CidadesAsync(string uf, CancellationToken ct);
    [Get("/bancos")] Task<IReadOnlyList<ItemLista>> BancosAsync(CancellationToken ct);

    [Get("/categorias")] Task<IReadOnlyList<ItemLista>> CategoriasAsync(CancellationToken ct);
    [Post("/categorias")] Task<long> CriarCategoriaAsync([Body] SalvarCategoria comando, CancellationToken ct);
    [Put("/categorias/{id}")] Task<long> AlterarCategoriaAsync(long id, [Body] SalvarCategoria comando, CancellationToken ct);
    [Delete("/categorias/{id}")] Task ExcluirCategoriaAsync(long id, CancellationToken ct);

    [Get("/grupos")] Task<IReadOnlyList<GrupoDto>> GruposAsync(CancellationToken ct);
    [Post("/grupos")] Task<long> CriarGrupoAsync([Body] SalvarGrupo comando, CancellationToken ct);
    [Put("/grupos/{id}")] Task<long> AlterarGrupoAsync(long id, [Body] SalvarGrupo comando, CancellationToken ct);
    [Delete("/grupos/{id}")] Task ExcluirGrupoAsync(long id, CancellationToken ct);

    [Get("/contas-correntes")] Task<IReadOnlyList<ContaCorrenteDto>> ContasAsync(CancellationToken ct);
    [Post("/contas-correntes")] Task<long> CriarContaAsync([Body] SalvarContaCorrente comando, CancellationToken ct);
    [Put("/contas-correntes/{id}")] Task<long> AlterarContaAsync(long id, [Body] SalvarContaCorrente comando, CancellationToken ct);

    [Get("/meios-pagamento")] Task<IReadOnlyList<MeioPagamentoDto>> MeiosAsync(CancellationToken ct);
    [Post("/meios-pagamento")] Task<long> CriarMeioAsync([Body] SalvarMeioPagamento comando, CancellationToken ct);
    [Put("/meios-pagamento/{id}")] Task<long> AlterarMeioAsync(long id, [Body] SalvarMeioPagamento comando, CancellationToken ct);

    [Get("/mesas")] Task<IReadOnlyList<MesaDto>> MesasAsync(CancellationToken ct);
    [Post("/mesas")] Task<long> CriarMesaAsync([Body] SalvarMesa comando, CancellationToken ct);
    [Put("/mesas/{id}")] Task<long> AlterarMesaAsync(long id, [Body] SalvarMesa comando, CancellationToken ct);

    [Get("/parametros")] Task<ParametrosDto> ParametrosAsync(CancellationToken ct);
    [Put("/parametros")] Task SalvarParametrosAsync([Body] ParametrosDto dados, CancellationToken ct);
    [Put("/cadastros/{cadastro}/{id}/ativo")] Task AlterarAtivoAsync(Cadastro cadastro, long id, [Body] bool ativo, CancellationToken ct);
}

public interface IProdutosApi
{
    [Get("/produtos")]
    Task<Pagina<ProdutoResumo>> ProdutosAsync(string? busca, [Query(CollectionFormat.Multi)] TipoProduto[]? tipos, long? grupoId, bool inativos, bool estoqueBaixo, int pagina, int tamanho, CancellationToken ct);
    [Get("/produtos/{id}")] Task<ProdutoDados> ProdutoAsync(long id, CancellationToken ct);
    [Post("/produtos")] Task<long> CriarProdutoAsync([Body] ProdutoDados dados, CancellationToken ct);
    [Put("/produtos/{id}")] Task<long> AlterarProdutoAsync(long id, [Body] ProdutoDados dados, CancellationToken ct);

    [Get("/fichas-tecnicas")] Task<IReadOnlyList<FichaResumo>> FichasAsync(string? busca, TipoProduto? tipo, CancellationToken ct);
    [Get("/fichas-tecnicas/{produtoId}")] Task<FichaDto> FichaAsync(long produtoId, CancellationToken ct);
    [Put("/fichas-tecnicas/{produtoId}")] Task<long> SalvarFichaAsync(long produtoId, [Body] SalvarFicha comando, CancellationToken ct);
    [Get("/producoes")] Task<Pagina<ProducaoDto>> ProducoesAsync(int pagina, CancellationToken ct);
    [Post("/producoes")] Task<long> ProduzirAsync([Body] RegistrarProducao comando, CancellationToken ct);
    [Get("/combos/{produtoId}")] Task<ComboDto> ComboAsync(long produtoId, CancellationToken ct);
    [Put("/combos/{produtoId}")] Task SalvarComboAsync(long produtoId, [Body] SalvarCombo comando, CancellationToken ct);
}

public interface IEstoqueApi
{
    [Get("/estoque/movimentos")]
    Task<Pagina<MovimentoDto>> MovimentosAsync(long? produtoId, OrigemMovimento? origem, [Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, int pagina, CancellationToken ct);
    [Post("/estoque/ajustes")] Task AjustarEstoqueAsync([Body] AjustarEstoque comando, CancellationToken ct);
}

public interface INotasApi
{
    [Get("/notas")]
    Task<Pagina<NotaResumo>> NotasAsync(string? busca, [Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, int pagina, CancellationToken ct);
    [Get("/notas/{id}")] Task<NotaDto> NotaAsync(long id, CancellationToken ct);
    [Post("/notas")] Task<long> ReceberNotaAsync([Body] ReceberNota comando, CancellationToken ct);
    [Get("/notas/importacoes")] Task<IReadOnlyList<ImportacaoResumo>> ImportacoesAsync(CancellationToken ct);
    [Multipart, Post("/notas/importacoes")] Task<Guid> ImportarXmlAsync([AliasAs("arquivo")] StreamPart arquivo, CancellationToken ct);
    [Get("/notas/importacoes/{id}")] Task<PreviaImportacao> PreviaAsync(Guid id, CancellationToken ct);
    [Post("/notas/importacoes/{id}/confirmar")] Task<long> ConfirmarImportacaoAsync(Guid id, [Body] ConfirmarImportacao comando, CancellationToken ct);
    [Delete("/notas/importacoes/{id}")] Task DescartarImportacaoAsync(Guid id, CancellationToken ct);

    [Get("/sefaz")] Task<SituacaoSefaz> SefazAsync(CancellationToken ct);
    [Get("/sefaz/notas")] Task<Pagina<NotaDestinada>> NotasSefazAsync(string? busca, bool todas, int pagina, CancellationToken ct);
    [Post("/sefaz/sincronizar")] Task<int> SincronizarSefazAsync(CancellationToken ct);
    [Post("/sefaz/notas/{chave}/baixar")] Task<NotaBaixada> BaixarNotaAsync(string chave, [Query] bool ciencia, CancellationToken ct);
    [Multipart, Put("/sefaz/certificado")] Task<DadosCertificado> EnviarCertificadoAsync([AliasAs("arquivo")] StreamPart arquivo, string senha, CancellationToken ct);
    [Delete("/sefaz/certificado")] Task RemoverCertificadoAsync(CancellationToken ct);
}

public interface IFinanceiroApi
{
    [Get("/titulos")]
    Task<ListaTitulos> TitulosAsync(TipoTitulo tipo, StatusTitulo? status, long? contaCorrenteId, string? busca, [Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, int pagina, CancellationToken ct);
    [Post("/titulos")] Task<int> LancarTituloAsync([Body] LancarTitulo comando, CancellationToken ct);
    [Post("/titulos/{id}/quitar")] Task QuitarTituloAsync(long id, [Body] QuitarTitulo comando, CancellationToken ct);
    [Post("/titulos/{id}/cancelar")] Task CancelarTituloAsync(long id, CancellationToken ct);

    [Get("/conciliacao")] Task<PainelConciliacao> ConciliacaoAsync(long contaId, StatusExtrato status, CancellationToken ct);
    [Multipart, Post("/conciliacao/extratos")] Task<ResultadoImportacao> ImportarExtratoAsync([AliasAs("arquivo")] StreamPart arquivo, string contaId, CancellationToken ct);
    [Post("/conciliacao")] Task<int> ConciliarAsync([Body] Conciliar comando, CancellationToken ct);
    [Get("/conciliacao/{id}")] Task<DetalheConciliacao> LinhaExtratoAsync(long id, string? busca, CancellationToken ct);
    [Post("/conciliacao/{id}/lancar")] Task LancarDoExtratoAsync(long id, [Body] LancarDoExtrato comando, CancellationToken ct);
    [Post("/conciliacao/{id}/ignorar")] Task IgnorarExtratoAsync(long id, CancellationToken ct);
    [Post("/conciliacao/{id}/desfazer")] Task DesfazerConciliacaoAsync(long id, CancellationToken ct);
}

public interface ISalaoApi
{
    [Get("/salao/mesas")] Task<IReadOnlyList<MesaMapa>> MapaMesasAsync(CancellationToken ct);
    [Post("/salao/mesas/{mesaId}/abrir")] Task<long> AbrirMesaAsync(long mesaId, [Body] AbrirMesa comando, CancellationToken ct);
    [Get("/salao/vendas/{id}")] Task<VendaDto> VendaAsync(long id, CancellationToken ct);
    [Post("/salao/vendas/{id}/itens")] Task RegistrarConsumoAsync(long id, [Body] RegistrarConsumo comando, CancellationToken ct);
    [Put("/salao/vendas/{id}/itens/{itemId}/quantidade")] Task AlterarQuantidadeAsync(long id, long itemId, [Body] decimal quantidade, CancellationToken ct);
    [Delete("/salao/vendas/{id}/itens/{itemId}")] Task CancelarItemAsync(long id, long itemId, CancellationToken ct);
    [Post("/salao/vendas/{id}/itens/{itemId}/transferir")] Task TransferirItemAsync(long id, long itemId, [Body] TransferirItem comando, CancellationToken ct);
    [Post("/salao/vendas/{id}/transferir")] Task TransferirMesaAsync(long id, [Body] TransferirMesa comando, CancellationToken ct);
    [Put("/salao/vendas/{id}/cliente")] Task IdentificarClienteAsync(long id, [Body] IdentificarCliente comando, CancellationToken ct);
    [Put("/salao/vendas/{id}/conta-solicitada")] Task SolicitarContaAsync(long id, [Body] bool solicitada, CancellationToken ct);
    [Post("/salao/vendas/{id}/pagamentos")] Task<PagamentoRealizado> PagarAsync(long id, [Body] RegistrarPagamento comando, CancellationToken ct);
    [Post("/salao/vendas/{id}/fechar")] Task FecharMesaAsync(long id, CancellationToken ct);

    [Get("/caixa/atual")] Task<CaixaDto?> CaixaAtualAsync(CancellationToken ct);
    [Get("/caixa/{id}")] Task<CaixaDto> CaixaAsync(long id, CancellationToken ct);
    [Get("/caixa")] Task<Pagina<CaixaResumo>> CaixasAsync(int pagina, CancellationToken ct);
    [Post("/caixa/abrir")] Task<long> AbrirCaixaAsync([Body] AbrirCaixa comando, CancellationToken ct);
    [Post("/caixa/movimentos")] Task MovimentarCaixaAsync([Body] MovimentarCaixa comando, CancellationToken ct);
    [Post("/caixa/fechar")] Task<CaixaDto> FecharCaixaAsync([Body] FecharCaixa comando, CancellationToken ct);
    [Post("/caixa/{id}/conferir")] Task ConferirCaixaAsync(long id, CancellationToken ct);
}

public interface IEntregasApi
{
    [Get("/entregas/mapa")] Task<MapaEntregas> MapaEntregasAsync(CancellationToken ct);
    [Get("/entregas")]
    Task<Pagina<EntregaResumo>> EntregasAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, StatusEntrega? status, long? entregadorId, string? busca, int pagina, CancellationToken ct);
    [Get("/entregas/{id}")] Task<EntregaDetalhe> EntregaAsync(long id, CancellationToken ct);
    [Get("/entregas/destinatario")] Task<Destinatario?> DestinatarioAsync(string telefone, CancellationToken ct);
    [Get("/entregas/cep/{cep}")] Task<EnderecoCep?> CepAsync(string cep, CancellationToken ct);
    [Get("/entregas/cotacao")] Task<Cotacao> CotarEntregaAsync(decimal latitude, decimal longitude, CancellationToken ct);
    [Get("/entregas/area")] Task<AreaEntrega> AreaEntregaAsync(CancellationToken ct);
    [Put("/entregas/area")] Task SalvarAreaEntregaAsync([Body] AreaEntrega area, CancellationToken ct);
    [Post("/entregas")] Task<long> CriarEntregaAsync([Body] CriarEntrega comando, CancellationToken ct);
    [Put("/entregas/{id}")] Task AlterarEntregaAsync(long id, [Body] AlterarEntrega comando, CancellationToken ct);
    [Put("/entregas/{id}/pronta")] Task MarcarProntaAsync(long id, [Body] bool pronta, CancellationToken ct);
    [Post("/entregas/saidas")] Task DespacharAsync([Body] DespacharEntregas comando, CancellationToken ct);
    [Post("/entregas/{id}/desfazer-saida")] Task DesfazerSaidaAsync(long id, CancellationToken ct);
    [Post("/entregas/{id}/entregue")] Task ConfirmarEntregaAsync(long id, [Body] ConfirmarEntrega comando, CancellationToken ct);
    [Post("/entregas/{id}/nao-entregue")] Task NaoEntregueAsync(long id, [Body] RegistrarNaoEntregue comando, CancellationToken ct);
    [Post("/entregas/{id}/reenviar")] Task ReenviarEntregaAsync(long id, CancellationToken ct);
    [Post("/entregas/{id}/cancelar")] Task CancelarEntregaAsync(long id, [Body] CancelarEntrega comando, CancellationToken ct);

    [Get("/entregadores")] Task<IReadOnlyList<EntregadorDto>> EntregadoresAsync(CancellationToken ct);
    [Post("/entregadores")] Task<long> CriarEntregadorAsync([Body] SalvarEntregador comando, CancellationToken ct);
    [Put("/entregadores/{id}")] Task<long> AlterarEntregadorAsync(long id, [Body] SalvarEntregador comando, CancellationToken ct);
    [Post("/entregadores/{id}/turno")] Task IniciarTurnoAsync(long id, CancellationToken ct);
    [Delete("/entregadores/{id}/turno")] Task EncerrarTurnoAsync(long id, CancellationToken ct);
    [Get("/entregadores/{id}/acerto")] Task<AcertoPendente> AcertoAsync(long id, CancellationToken ct);
    [Post("/entregadores/{id}/acerto")] Task<AcertoFeito> FecharAcertoAsync(long id, [Body] FecharAcerto comando, CancellationToken ct);

    // Celular do entregador, com o login dele.
    [Get("/entregador")] Task<PainelEntregador> MeuPainelAsync(CancellationToken ct);
    [Post("/entregador/aviso")] Task ConfirmarAvisoAsync(CancellationToken ct);
    [Post("/entregador/turno")] Task IniciarMeuTurnoAsync(CancellationToken ct);
    [Delete("/entregador/turno")] Task EncerrarMeuTurnoAsync(CancellationToken ct);
    [Post("/entregador/posicoes")] Task<bool> EnviarPosicoesAsync([Body] IReadOnlyList<LeituraGps> leituras, CancellationToken ct);
    [Post("/entregador/entregas/{id}/entregue")] Task ConfirmarMinhaEntregaAsync(long id, [Body] ConfirmarEntrega comando, CancellationToken ct);
    [Post("/entregador/entregas/{id}/nao-entregue")] Task MinhaNaoEntregueAsync(long id, [Body] RegistrarNaoEntregue comando, CancellationToken ct);
    [Post("/entregador/rastreador")] Task<ChaveRastreador> GerarMeuRastreadorAsync(CancellationToken ct);

    // Sem login.
    [Get("/rastreio/{token}")] Task<Rastreio> RastreioAsync(Guid token, CancellationToken ct);
    [Post("/rastreio/{token}/avaliacao")] Task AvaliarEntregaAsync(Guid token, [Body] AvaliarEntrega comando, CancellationToken ct);
    [Post("/rastreio/rastreador")] Task<bool> RepassarRastreadorAsync([Header("Authorization")] string credencial, [Body] JsonElement mensagem, CancellationToken ct);
}

public interface IPrivacidadeApi
{
    [Get("/privacidade/aviso")] Task<AvisoPrivacidade> AvisoPrivacidadeAsync(CancellationToken ct);
    [Get("/privacidade")] Task<PainelPrivacidade> PrivacidadeAsync(CancellationToken ct);
    [Post("/privacidade/pessoas/{id}/exportacao")] Task<DadosTitular> ExportarPessoaAsync(long id, CancellationToken ct);
    [Post("/privacidade/pessoas/{id}/eliminacao")] Task EliminarPessoaAsync(long id, CancellationToken ct);
    [Post("/privacidade/clientes-inativos/eliminacao")] Task<int> EliminarInativosAsync(CancellationToken ct);
}

public interface IRelatoriosApi
{
    [Get("/relatorios/entregas")] Task<RelatorioEntregasDto> RelatorioEntregasAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, CancellationToken ct);
    [Get("/relatorios/painel")] Task<Painel> PainelAsync(PeriodoPainel periodo, CancellationToken ct);
    [Get("/relatorios/faturamento")] Task<IReadOnlyList<FaturamentoDia>> FaturamentoAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, CancellationToken ct);
    [Get("/relatorios/ranking")] Task<IReadOnlyList<RankingProduto>> RankingAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, OrdemRanking ordem, CancellationToken ct);
    [Get("/relatorios/fluxo-caixa")] Task<FluxoCaixa> FluxoCaixaAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, long? contaCorrenteId, CancellationToken ct);
    [Get("/relatorios/mapa-clientes")] Task<IReadOnlyList<RegiaoClientes>> MapaClientesAsync([Query(Format = "yyyy-MM-dd")] DateOnly? de, [Query(Format = "yyyy-MM-dd")] DateOnly? ate, CancellationToken ct);
}
