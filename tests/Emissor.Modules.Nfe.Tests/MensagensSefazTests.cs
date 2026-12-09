using System.Xml.Linq;
using Emissor.Contracts.Emitentes;
using Emissor.Modules.Nfe.Application.Ports;
using Emissor.Modules.Nfe.Domain;
using Emissor.Modules.Nfe.Infrastructure.Sefaz;

namespace Emissor.Modules.Nfe.Tests;

/// <summary>As mensagens de ida e os retornos descritos no Manual de Orientacao do Contribuinte.</summary>
[TestClass]
public sealed class MensagensSefazTests
{
    private const string Chave = "33261000012345678909550010000000011080676244";
    private static readonly XNamespace Ns = MensagensSefaz.Ns;

    [TestMethod]
    public void ConsStatServ_tem_versao_ambiente_uf_e_servico()
    {
        var xml = XElement.Parse(MensagensSefaz.ConsStatServ(33, AmbienteSefaz.Homologacao));

        Assert.AreEqual(Ns + "consStatServ", xml.Name);
        Assert.AreEqual("4.00", xml.Attribute("versao")!.Value);
        Assert.AreEqual("2", xml.Element(Ns + "tpAmb")!.Value);
        Assert.AreEqual("33", xml.Element(Ns + "cUF")!.Value);
        Assert.AreEqual("STATUS", xml.Element(Ns + "xServ")!.Value);
    }

    [TestMethod]
    public void EnviNFe_embute_a_nota_sem_alterar_um_byte_e_pede_sincrono()
    {
        const string nfe = """<NFe xmlns="http://www.portalfiscal.inf.br/nfe"><infNFe versao="4.00" Id="NFe33261000012345678909550010000000011080676244"><ide/></infNFe></NFe>""";

        var envio = MensagensSefaz.EnviNFe(42, nfe);

        StringAssert.Contains(envio, nfe);
        var xml = XElement.Parse(envio);
        Assert.AreEqual("000000000000042", xml.Element(Ns + "idLote")!.Value);
        Assert.AreEqual("1", xml.Element(Ns + "indSinc")!.Value);
        Assert.IsNotNull(xml.Element(Ns + "NFe"));
    }

    [TestMethod]
    public void Envelope_soap12_coloca_a_mensagem_no_namespace_do_servico()
    {
        var envelope = XDocument.Parse(MensagensSefaz.Envelope(ServicoSefaz.Autorizacao, MensagensSefaz.ConsSitNFe(AmbienteSefaz.Producao, ChaveAcesso.Parse(Chave).Value!)));

        var dados = envelope.Descendants().Single(e => e.Name.LocalName == "nfeDadosMsg");
        Assert.AreEqual("http://www.portalfiscal.inf.br/nfe/wsdl/NFeAutorizacao4", dados.Name.NamespaceName);
        Assert.AreEqual(Ns + "consSitNFe", dados.Elements().Single().Name);
    }

    [TestMethod]
    public void Le_retEnviNFe_sincrono_com_protocolo_de_autorizacao()
    {
        var resposta = Envelope("NFeAutorizacao4", $"""
            <retEnviNFe xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00">
              <tpAmb>2</tpAmb><verAplic>SVRS202609</verAplic><cStat>104</cStat><xMotivo>Lote processado</xMotivo><cUF>33</cUF>
              <dhRecbto>2026-10-12T10:00:00-03:00</dhRecbto>
              <protNFe versao="4.00"><infProt Id="ID333260000000001"><tpAmb>2</tpAmb><verAplic>SVRS202609</verAplic>
                <chNFe>{Chave}</chNFe><dhRecbto>2026-10-12T10:00:01-03:00</dhRecbto><nProt>333260000000001</nProt>
                <digVal>abc=</digVal><cStat>100</cStat><xMotivo>Autorizado o uso da NF-e</xMotivo></infProt></protNFe>
            </retEnviNFe>
            """);

        var retorno = MensagensSefaz.LerRetEnviNFe(MensagensSefaz.ExtrairResultado(resposta));

        Assert.AreEqual(104, retorno.CStat);
        Assert.IsNull(retorno.Recibo);
        Assert.AreEqual(100, retorno.Protocolo!.CStat);
        Assert.AreEqual("333260000000001", retorno.Protocolo.Numero);
        Assert.AreEqual(new DateTimeOffset(2026, 10, 12, 10, 0, 1, TimeSpan.FromHours(-3)), retorno.Protocolo.Recebimento);
        StringAssert.StartsWith(retorno.Protocolo.XmlProtNfe, "<protNFe");
        StringAssert.Contains(retorno.Protocolo.XmlProtNfe, "<nProt>333260000000001</nProt>");
    }

    [TestMethod]
    public void Le_retEnviNFe_assincrono_com_recibo()
    {
        var resposta = Envelope("NFeAutorizacao4", """
            <retEnviNFe xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00">
              <tpAmb>2</tpAmb><verAplic>SVRS</verAplic><cStat>103</cStat><xMotivo>Lote recebido com sucesso</xMotivo><cUF>33</cUF>
              <dhRecbto>2026-10-12T10:00:00-03:00</dhRecbto><infRec><nRec>433000000000123</nRec><tMed>1</tMed></infRec>
            </retEnviNFe>
            """);

        var retorno = MensagensSefaz.LerRetEnviNFe(MensagensSefaz.ExtrairResultado(resposta));

        Assert.AreEqual(103, retorno.CStat);
        Assert.AreEqual("433000000000123", retorno.Recibo);
        Assert.IsNull(retorno.Protocolo);
    }

    [TestMethod]
    public void Le_retConsSitNFe_e_retConsStatServ()
    {
        var consulta = MensagensSefaz.LerRetConsSitNFe(MensagensSefaz.ExtrairResultado(Envelope("NFeConsultaProtocolo4", """
            <retConsSitNFe xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00">
              <tpAmb>2</tpAmb><verAplic>SVRS</verAplic><cStat>217</cStat><xMotivo>Rejeicao: NF-e nao consta na base de dados da SEFAZ</xMotivo><cUF>33</cUF>
            </retConsSitNFe>
            """)));
        Assert.AreEqual(217, consulta.CStat);
        Assert.IsNull(consulta.Protocolo);

        var status = MensagensSefaz.LerRetConsStatServ(MensagensSefaz.ExtrairResultado(Envelope("NFeStatusServico4", """
            <retConsStatServ xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00">
              <tpAmb>2</tpAmb><verAplic>SVRS</verAplic><cStat>107</cStat><xMotivo>Servico em Operacao</xMotivo><cUF>33</cUF>
              <dhRecbto>2026-10-12T10:00:00-03:00</dhRecbto><tMed>1</tMed>
            </retConsStatServ>
            """)));
        Assert.AreEqual(107, status.CStat);
        Assert.AreEqual(1, status.TempoMedioSegundos);
    }

    [TestMethod]
    public void Falha_soap_e_resposta_estranha_viram_sefaz_indisponivel()
    {
        var falha = """
            <soap:Envelope xmlns:soap="http://www.w3.org/2003/05/soap-envelope"><soap:Body><soap:Fault>
              <soap:Code><soap:Value>soap:Receiver</soap:Value></soap:Code>
              <soap:Reason><soap:Text xml:lang="pt">Erro interno do servidor</soap:Text></soap:Reason>
            </soap:Fault></soap:Body></soap:Envelope>
            """;
        var ex = Assert.ThrowsExactly<SefazIndisponivelException>(() => MensagensSefaz.ExtrairResultado(falha));
        StringAssert.Contains(ex.Message, "Erro interno do servidor");

        Assert.ThrowsExactly<SefazIndisponivelException>(() => MensagensSefaz.ExtrairResultado("<html>manutencao</html>"));
        Assert.ThrowsExactly<SefazIndisponivelException>(() => MensagensSefaz.ExtrairResultado("isso nao e xml"));
    }

    [TestMethod]
    public void ProcNFe_junta_nota_e_protocolo_no_namespace_da_nfe()
    {
        var proc = XElement.Parse(MensagensSefaz.ProcNFe("""<NFe xmlns="http://www.portalfiscal.inf.br/nfe"><infNFe/></NFe>""", """<protNFe xmlns="http://www.portalfiscal.inf.br/nfe" versao="4.00"><infProt/></protNFe>"""));

        Assert.AreEqual(Ns + "nfeProc", proc.Name);
        Assert.AreEqual("4.00", proc.Attribute("versao")!.Value);
        Assert.AreEqual(Ns + "NFe", proc.Elements().First().Name);
        Assert.AreEqual(Ns + "protNFe", proc.Elements().Last().Name);
    }

    [TestMethod]
    public void Enderecos_do_svrs_por_ambiente_e_servico()
    {
        Assert.AreEqual("SVRS", EnderecosSefaz.Autorizador("RJ"));
        Assert.AreEqual("https://nfe-homologacao.svrs.rs.gov.br/ws/NfeAutorizacao/NFeAutorizacao4.asmx", EnderecosSefaz.Url("RJ", AmbienteSefaz.Homologacao, ServicoSefaz.Autorizacao).ToString());
        Assert.AreEqual("https://nfe.svrs.rs.gov.br/ws/NfeStatusServico/NfeStatusServico4.asmx", EnderecosSefaz.Url("RJ", AmbienteSefaz.Producao, ServicoSefaz.StatusServico).ToString());
        Assert.AreEqual("https://nfe.svrs.rs.gov.br/ws/NfeConsulta/NfeConsulta4.asmx", EnderecosSefaz.Url("ES", AmbienteSefaz.Producao, ServicoSefaz.ConsultaProtocolo).ToString());
        Assert.AreEqual("http://www.portalfiscal.inf.br/nfe/wsdl/NFeAutorizacao4/nfeAutorizacaoLote", EnderecosSefaz.Action(ServicoSefaz.Autorizacao));
        Assert.AreEqual("http://www.portalfiscal.inf.br/nfe/wsdl/NFeStatusServico4/nfeStatusServicoNF", EnderecosSefaz.Action(ServicoSefaz.StatusServico));
        Assert.AreEqual("http://www.portalfiscal.inf.br/nfe/wsdl/NFeConsultaProtocolo4/nfeConsultaNF", EnderecosSefaz.Action(ServicoSefaz.ConsultaProtocolo));
        Assert.ThrowsExactly<NotSupportedException>(() => EnderecosSefaz.Url("SP", AmbienteSefaz.Producao, ServicoSefaz.Autorizacao));
    }

    private static string Envelope(string servico, string resultado) =>
        $"""<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://www.w3.org/2003/05/soap-envelope"><soap:Body><nfeResultMsg xmlns="http://www.portalfiscal.inf.br/nfe/wsdl/{servico}">{resultado}</nfeResultMsg></soap:Body></soap:Envelope>""";

    [TestMethod]
    public void ConsCad_pede_o_cnpj_na_uf_no_leiaute_2_00_sem_ambiente()
    {
        var xml = XElement.Parse(MensagensSefaz.ConsCad("SP", "11222333000181"));

        Assert.AreEqual(Ns + "ConsCad", xml.Name);
        Assert.AreEqual("2.00", xml.Attribute("versao")!.Value);
        var infCons = xml.Element(Ns + "infCons")!;
        Assert.AreEqual("CONS-CAD", infCons.Element(Ns + "xServ")!.Value);
        Assert.AreEqual("SP", infCons.Element(Ns + "UF")!.Value);
        Assert.AreEqual("11222333000181", infCons.Element(Ns + "CNPJ")!.Value);
        Assert.IsNull(xml.Descendants(Ns + "tpAmb").FirstOrDefault());
    }

    [TestMethod]
    public void Le_retConsCad_com_duas_inscricoes_e_o_endereco()
    {
        var retorno = XElement.Parse($$"""
            <retConsCad xmlns="{{Ns}}" versao="2.00"><infCons><verAplic>SP_NFE_PL_008i2</verAplic><cStat>112</cStat>
            <xMotivo>Consulta cadastro com mais de uma ocorrencia</xMotivo><UF>SP</UF><CNPJ>11222333000181</CNPJ>
            <dhCons>2026-12-09T10:00:00-03:00</dhCons><cUF>35</cUF>
            <infCad><IE>110042490114</IE><CNPJ>11222333000181</CNPJ><UF>SP</UF><cSit>1</cSit><indCredNFe>1</indCredNFe>
            <indCredCTe>4</indCredCTe><xNome>MERCADO EXEMPLO LTDA</xNome><xFant>MERCADO EXEMPLO</xFant>
            <xRegApur>NORMAL - REGIME PERIÓDICO DE APURAÇÃO</xRegApur><CNAE>4711302</CNAE><dIniAtiv>2010-03-01</dIniAtiv>
            <dUltSit>2010-03-01</dUltSit><ender><xLgr>RUA DAS FLORES</xLgr><nro>10</nro><xBairro>CENTRO</xBairro>
            <cMun>3550308</cMun><xMun>SAO PAULO</xMun><CEP>01001000</CEP></ender></infCad>
            <infCad><IE>110042490115</IE><CNPJ>11222333000181</CNPJ><UF>SP</UF><cSit>0</cSit><indCredNFe>4</indCredNFe>
            <indCredCTe>4</indCredCTe><xNome>MERCADO EXEMPLO LTDA</xNome><dBaixa>2020-01-31</dBaixa></infCad>
            </infCons></retConsCad>
            """);

        var lido = MensagensSefaz.LerRetConsCad(retorno);

        Assert.AreEqual(112, lido.CStat);
        Assert.AreEqual(2, lido.Contribuintes.Count);
        var ativo = lido.Contribuintes[0];
        Assert.AreEqual("110042490114", ativo.InscricaoEstadual);
        Assert.IsTrue(ativo.Habilitado);
        Assert.AreEqual(1, ativo.CredenciamentoNfe);
        Assert.AreEqual("MERCADO EXEMPLO", ativo.NomeFantasia);
        Assert.AreEqual(new DateOnly(2010, 3, 1), ativo.InicioAtividade);
        Assert.AreEqual(3550308, ativo.Endereco!.CodigoMunicipio);
        Assert.IsNull(ativo.Endereco.Complemento);
        var baixado = lido.Contribuintes[1];
        Assert.IsFalse(baixado.Habilitado);
        Assert.AreEqual(new DateOnly(2020, 1, 31), baixado.Baixa);
        Assert.IsNull(baixado.Endereco);
        Assert.IsNull(baixado.NomeFantasia);
    }

    [TestMethod]
    public void Le_retConsCad_sem_contribuinte()
    {
        var retorno = XElement.Parse($$"""
            <retConsCad xmlns="{{Ns}}" versao="2.00"><infCons><verAplic>SVRS</verAplic><cStat>259</cStat>
            <xMotivo>Rejeicao: CNPJ da consulta nao cadastrado como contribuinte na UF</xMotivo><UF>RJ</UF>
            <CNPJ>11222333000181</CNPJ><dhCons>2026-12-09T10:00:00-03:00</dhCons><cUF>33</cUF></infCons></retConsCad>
            """);

        var lido = MensagensSefaz.LerRetConsCad(retorno);

        Assert.AreEqual(259, lido.CStat);
        Assert.AreEqual(0, lido.Contribuintes.Count);
    }

    [TestMethod]
    public void Consulta_cadastro_vai_a_sefaz_da_uf_consultada()
    {
        Assert.AreEqual("https://nfe.fazenda.sp.gov.br/ws/cadconsultacadastro4.asmx", EnderecosSefaz.UrlConsultaCadastro("SP", AmbienteSefaz.Producao).ToString());
        Assert.AreEqual("https://nfe.fazenda.mg.gov.br/nfe2/services/CadConsultaCadastro4", EnderecosSefaz.UrlConsultaCadastro("MG", AmbienteSefaz.Producao).ToString());
        Assert.AreEqual("https://cad.svrs.rs.gov.br/ws/cadconsultacadastro/cadconsultacadastro4.asmx", EnderecosSefaz.UrlConsultaCadastro("RJ", AmbienteSefaz.Producao).ToString());
        Assert.AreEqual("https://cad-homologacao.svrs.rs.gov.br/ws/cadconsultacadastro/cadconsultacadastro4.asmx", EnderecosSefaz.UrlConsultaCadastro("RJ", AmbienteSefaz.Homologacao).ToString());
        Assert.AreEqual("SVRS", EnderecosSefaz.AutorizadorConsultaCadastro("RJ"));
        Assert.AreEqual("MG", EnderecosSefaz.AutorizadorConsultaCadastro("MG"));
        Assert.IsFalse(EnderecosSefaz.AtendeConsultaCadastro("BA"));
        Assert.AreEqual(
            "http://www.portalfiscal.inf.br/nfe/wsdl/CadConsultaCadastro4/consultaCadastro",
            EnderecosSefaz.Action(ServicoSefaz.ConsultaCadastro));
    }
}
