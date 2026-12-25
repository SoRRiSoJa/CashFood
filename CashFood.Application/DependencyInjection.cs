using System.Globalization;
using CashFood.Application.Cozinha;
using CashFood.Application.Estoque;
using CashFood.Application.Notas;
using Microsoft.Extensions.DependencyInjection;

namespace CashFood.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR");
        services.AddMediatR(c =>
        {
            c.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            c.AddOpenBehavior(typeof(ValidacaoBehavior<,>));
            c.AddOpenBehavior(typeof(TransacaoBehavior<,>));
        });
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<EstoqueServico>();
        services.AddScoped<CustoServico>();
        services.AddScoped<RecebimentoServico>();
        services.AddScoped<SefazServico>();
        return services;
    }
}
