using CashFood.Application.Cadastros;
using CashFood.Application.Caixas;
using CashFood.Application.Cozinha;
using CashFood.Application.Financeiro;
using CashFood.Application.Notas;
using CashFood.Application.Produtos;
using CashFood.Application.Relatorios;
using CashFood.Application.Seguranca;
using CashFood.Application.Vendas;
using CashFood.Infrastructure.Entregas;
using CashFood.Infrastructure.Financeiro;
using CashFood.Infrastructure.Mensageria;
using CashFood.Infrastructure.Notas;
using CashFood.Infrastructure.Repositorios;
using CashFood.Infrastructure.Seguranca;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CashFood.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuracao)
    {
        ConfiguracaoDapper.Iniciar();
        services.AddOptions<JwtOpcoes>().Bind(configuracao.GetSection(JwtOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<EstabelecimentoOpcoes>().Bind(configuracao.GetSection(EstabelecimentoOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<SeedOpcoes>().Bind(configuracao.GetSection(SeedOpcoes.Secao));

        services.AddOptions<SefazOpcoes>().Bind(configuracao.GetSection(SefazOpcoes.Secao)).ValidateDataAnnotations().ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(sp =>
        {
            var conexao = new NpgsqlConnectionStringBuilder(sp.GetRequiredService<IConfiguration>().GetConnectionString("CashFood")
                ?? throw new InvalidOperationException("Defina ConnectionStrings__CashFood."))
            {
                Timezone = sp.GetRequiredService<IOptions<EstabelecimentoOpcoes>>().Value.FusoHorario
            };
            return new NpgsqlDataSourceBuilder(conexao.ConnectionString).UseLoggerFactory(sp.GetRequiredService<ILoggerFactory>()).Build();
        });

        services.AddScoped<SessaoDb>();
        services.AddScoped<IUnidadeDeTrabalho>(sp => sp.GetRequiredService<SessaoDb>());
        services.AddScoped<IOutbox, Outbox>();
        services.AddScoped<IIdempotencia, Idempotencia>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<IPessoaRepository, PessoaRepository>();
        services.AddScoped<ICadastroRepository, CadastroRepository>();
        services.AddScoped<IProdutoRepository, ProdutoRepository>();
        services.AddScoped<ICozinhaRepository, CozinhaRepository>();
        services.AddScoped<INotaRepository, NotaRepository>();
        services.AddScoped<ITituloRepository, TituloRepository>();
        services.AddScoped<IConciliacaoRepository, ConciliacaoRepository>();
        services.AddScoped<ISefazRepository, SefazRepository>();
        services.AddScoped<ICaixaRepository, CaixaRepository>();
        services.AddScoped<IVendaRepository, VendaRepository>();
        services.AddScoped<IRelatorioRepository, RelatorioRepository>();
        services.AddScoped<IPainelRepository, PainelRepository>();

        services.AddSingleton<IRelogio, Relogio>();
        services.AddSingleton<ISenhaServico, SenhaServico>();
        services.AddSingleton<ITokenServico, TokenServico>();
        services.AddSingleton<INfeLeitor, NfeLeitor>();
        services.AddSingleton<IExtratoLeitor, ExtratoLeitor>();
        services.AddSingleton<ICertificadoServico, CertificadoServico>();
        services.AddSingleton<ISefazTransporte, SefazTransporte>();
        services.AddSingleton<ISefazCliente, SefazCliente>();
        services.AddEntregas(configuracao);
        services.AddTransient<Migrador>();
        services.AddHostedService<ProcessadorOutbox>();
        services.AddHostedService<SincronizadorSefaz>();
        return services;
    }
}
