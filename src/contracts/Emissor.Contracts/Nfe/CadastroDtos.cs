using Emissor.Contracts.Emitentes;

namespace Emissor.Contracts.Nfe;

/// <summary>
/// Retorno da consulta cadastro (CadConsultaCadastro4) de um CNPJ na SEFAZ da UF dele. 111 traz um
/// contribuinte; 112, mais de um (o CNPJ com mais de uma inscricao estadual na UF); qualquer outro
/// cStat vem com a lista vazia (259: o CNPJ nao e contribuinte de ICMS na UF; 656: consumo
/// indevido, espere antes de repetir). So a producao traz dados reais.
/// </summary>
/// <param name="Autorizador">Quem respondeu: a sigla da propria UF (SP, MG) ou <c>SVRS</c>.</param>
public sealed record ConsultaCadastroResponse(
    int CStat,
    string XMotivo,
    string Uf,
    AmbienteSefaz Ambiente,
    string Autorizador,
    IReadOnlyList<ContribuinteResponse> Contribuintes);

/// <summary>Uma inscricao estadual do contribuinte (o <c>infCad</c>).</summary>
/// <param name="Habilitado">Campo <c>cSit</c>: a inscricao esta habilitada.</param>
/// <param name="CredenciamentoNfe">Campo <c>indCredNFe</c>: 0 nao credenciado, 1 credenciado, 2 obrigatorio total, 3 obrigatorio parcial, 4 a SEFAZ nao informa.</param>
/// <param name="RegimeApuracao">Campo <c>xRegApur</c>, como a UF escreve (ex.: "NORMAL - REGIME PERIÓDICO DE APURAÇÃO", "SIMPLES NACIONAL").</param>
public sealed record ContribuinteResponse(
    string? InscricaoEstadual,
    string? Cnpj,
    string? Cpf,
    string Uf,
    bool Habilitado,
    int? CredenciamentoNfe,
    string? Nome,
    string? NomeFantasia,
    string? RegimeApuracao,
    string? Cnae,
    DateOnly? InicioAtividade,
    DateOnly? UltimaSituacao,
    DateOnly? Baixa,
    EnderecoContribuinteResponse? Endereco);

/// <summary>O endereco que a UF informa. Cada UF preenche o que quer: tudo e opcional.</summary>
/// <param name="CodigoMunicipio">Codigo IBGE do municipio (7 digitos).</param>
public sealed record EnderecoContribuinteResponse(
    string? Logradouro,
    string? Numero,
    string? Complemento,
    string? Bairro,
    int? CodigoMunicipio,
    string? Municipio,
    string? Cep);
