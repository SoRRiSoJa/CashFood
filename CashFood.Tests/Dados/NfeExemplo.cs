using System.Globalization;
using Bogus;

namespace CashFood.Tests.Dados;

public sealed record ItemExemplo(string Codigo, string Descricao, string Unidade, decimal Quantidade, decimal Preco, string Gtin = "SEM GTIN", decimal Ipi = 0, decimal St = 0, decimal Frete = 0, decimal Desconto = 0);

/// <summary>NF-e sintética, com emitente fictício e chave de acesso de dígito válido.</summary>
public static class NfeExemplo
{
    private static readonly Faker Faker = new("pt_BR");
    private static int _numero = Random.Shared.Next(1000, 500_000);

    public static string Cnpj()
    {
        var b = Faker.Random.ReplaceNumbers("########") + "0001";
        foreach (var pesos in (int[][])[[5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]]) b += Digito(b.Zip(pesos, (c, p) => (c - '0') * p).Sum());
        return b;
    }

    public static (string Chave, string Xml) Gerar(string emitente, params ItemExemplo[] itens)
    {
        var numero = Interlocked.Increment(ref _numero);
        var hoje = DateTime.UtcNow.AddDays(-1);
        var corpo = $"35{hoje:yyMM}{emitente}55001{numero:000000000}1{Faker.Random.ReplaceNumbers("########")}";
        var chave = corpo + Digito(corpo.Reverse().Select((c, i) => (c - '0') * (2 + i % 8)).Sum());
        decimal Soma(Func<ItemExemplo, decimal> f) => itens.Sum(f);
        var produtos = Soma(i => Math.Round(i.Quantidade * i.Preco, 2));
        var total = produtos + Soma(i => i.Ipi) + Soma(i => i.St) + Soma(i => i.Frete) - Soma(i => i.Desconto);

        var det = string.Concat(itens.Select((i, n) => $"""
            <det nItem="{n + 1}"><prod><cProd>{i.Codigo}</cProd><cEAN>{i.Gtin}</cEAN><xProd>{i.Descricao}</xProd><NCM>22021000</NCM><CFOP>5102</CFOP>
            <uCom>{i.Unidade}</uCom><qCom>{N(i.Quantidade)}</qCom><vUnCom>{N(i.Preco)}</vUnCom><vProd>{N(Math.Round(i.Quantidade * i.Preco, 2))}</vProd>
            <cEANTrib>{i.Gtin}</cEANTrib><uTrib>{i.Unidade}</uTrib><qTrib>{N(i.Quantidade)}</qTrib><vUnTrib>{N(i.Preco)}</vUnTrib>
            <vFrete>{N(i.Frete)}</vFrete><vDesc>{N(i.Desconto)}</vDesc><indTot>1</indTot></prod>
            <imposto><ICMS><ICMS10><orig>0</orig><CST>10</CST><vICMSST>{N(i.St)}</vICMSST></ICMS10></ICMS><IPI><IPITrib><CST>50</CST><vIPI>{N(i.Ipi)}</vIPI></IPITrib></IPI></imposto></det>
            """));
        return (chave, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <nfeProc xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00"><NFe><infNFe Id="NFe{chave}" versao="4.00">
            <ide><cUF>35</cUF><mod>55</mod><serie>1</serie><nNF>{numero}</nNF><dhEmi>{hoje:yyyy-MM-dd}T10:00:00-03:00</dhEmi><tpNF>1</tpNF><tpAmb>1</tpAmb><finNFe>1</finNFe></ide>
            <emit><CNPJ>{emitente}</CNPJ><xNome>Fornecedor {emitente[..4]} Ltda</xNome><enderEmit><xLgr>Rua A</xLgr><nro>1</nro><xBairro>Centro</xBairro><cMun>3550308</cMun><UF>SP</UF></enderEmit></emit>
            {det}
            <total><ICMSTot><vBC>0.00</vBC><vICMS>0.00</vICMS><vBCST>0.00</vBCST><vST>{N(Soma(i => i.St))}</vST><vProd>{N(produtos)}</vProd><vFrete>{N(Soma(i => i.Frete))}</vFrete><vSeg>0.00</vSeg><vDesc>{N(Soma(i => i.Desconto))}</vDesc><vIPI>{N(Soma(i => i.Ipi))}</vIPI><vOutro>0.00</vOutro><vNF>{N(total)}</vNF></ICMSTot></total>
            <cobr><dup><nDup>001</nDup><dVenc>{hoje.AddDays(30):yyyy-MM-dd}</dVenc><vDup>{N(total)}</vDup></dup></cobr>
            <pag><detPag><tPag>15</tPag><vPag>{N(total)}</vPag></detPag></pag></infNFe></NFe>
            <protNFe versao="4.00"><infProt><chNFe>{chave}</chNFe><cStat>100</cStat></infProt></protNFe></nfeProc>
            """);
    }

    private static string N(decimal v) => v.ToString("0.00##", CultureInfo.InvariantCulture);
    private static int Digito(int soma) => soma % 11 < 2 ? 0 : 11 - soma % 11;
}
