using Emissor.BuildingBlocks;
using Emissor.Contracts.Nfe;
using Emissor.Modules.Emitentes.Application.Ports;
using Emissor.Modules.Nfe.Application.Ports;
using Emissor.Modules.Nfe.Domain;
using Emissor.Modules.Nfe.Infrastructure.Sefaz;

namespace Emissor.Modules.Nfe.Application.Consulta;

/// <summary>
/// A consulta cadastro (ADR-026): o cadastro de ICMS de um CNPJ na SEFAZ da UF dele, com o
/// certificado do emitente. E o que traz a inscricao estadual que as bases abertas da Receita nao
/// tem. A resposta vai como a SEFAZ deu: 111/112 com os contribuintes, e qualquer outro cStat (259,
/// "nao e contribuinte na UF"; 656, consumo indevido) sem nenhum, para quem chama decidir.
/// </summary>
public sealed class ConsultarCadastroHandler(
    IEmitenteRepository emitentes,
    ISefazGateway sefaz,
    ICertificadoAbridor certificados)
{
    public async Task<Result<ConsultaCadastroResponse>> HandleAsync(Guid emitenteId, string? uf, string? cnpj, CancellationToken cancellationToken)
    {
        var documento = DocumentoFiscal.SomenteCaracteresValidos(cnpj);

        if (!DocumentoFiscal.IsCnpjValido(documento))
            return Result<ConsultaCadastroResponse>.Failure(NfeErrors.ConsultaCadastroCnpjInvalido);

        var sigla = uf?.Trim().ToUpperInvariant() ?? string.Empty;

        if (sigla.Length != 2 || !Uf.Existe(sigla))
            return Result<ConsultaCadastroResponse>.Failure(NfeErrors.ConsultaCadastroUfInvalida);

        if (!EnderecosSefaz.AtendeConsultaCadastro(sigla))
            return Result<ConsultaCadastroResponse>.Failure(NfeErrors.ConsultaCadastroUfNaoAtendida);

        var emitente = await emitentes.GetAsync(emitenteId, cancellationToken);

        if (emitente is null)
            return Result<ConsultaCadastroResponse>.Failure(NfeErrors.EmitenteNaoEncontrado);

        if (emitente.Certificado is null)
            return Result<ConsultaCadastroResponse>.Failure(NfeErrors.EmitenteSemCertificado);

        var certificado = certificados.Abrir(emitente.Certificado);

        if (certificado.IsFailure)
            return certificado.FailAs<ConsultaCadastroResponse>();

        using var x509 = certificado.Value!;

        try
        {
            var retorno = await sefaz.ConsultarCadastroAsync(sigla, emitente.Ambiente, x509, documento, cancellationToken);

            return Result<ConsultaCadastroResponse>.Success(new ConsultaCadastroResponse(
                retorno.CStat,
                retorno.XMotivo,
                sigla,
                emitente.Ambiente,
                EnderecosSefaz.AutorizadorConsultaCadastro(sigla),
                retorno.Contribuintes.Select(ParaResponse).ToList()));
        }
        catch (SefazIndisponivelException ex)
        {
            return Result<ConsultaCadastroResponse>.Failure(NfeErrors.SefazIndisponivel with { Message = ex.Message });
        }
    }

    private static ContribuinteResponse ParaResponse(ContribuinteSefaz contribuinte) => new(
        contribuinte.InscricaoEstadual,
        contribuinte.Cnpj,
        contribuinte.Cpf,
        contribuinte.Uf,
        contribuinte.Habilitado,
        contribuinte.CredenciamentoNfe,
        contribuinte.Nome,
        contribuinte.NomeFantasia,
        contribuinte.RegimeApuracao,
        contribuinte.Cnae,
        contribuinte.InicioAtividade,
        contribuinte.UltimaSituacao,
        contribuinte.Baixa,
        contribuinte.Endereco is { } endereco
            ? new EnderecoContribuinteResponse(
                endereco.Logradouro,
                endereco.Numero,
                endereco.Complemento,
                endereco.Bairro,
                endereco.CodigoMunicipio,
                endereco.Municipio,
                endereco.Cep)
            : null);
}
