using System;
using SQLite;
using Postgrest.Attributes;

namespace InovaLog.Models
{
    [SQLite.Table("rotas")]
    [Postgrest.Attributes.Table("rotas")]
    public class Rota : BaseModel
    {
        [SQLite.PrimaryKey, SQLite.Column("id")]
        [Postgrest.Attributes.PrimaryKey("id", false)]
        public string Id { get; set; }

        [SQLite.Column("tipo_rota")]
        [Postgrest.Attributes.Column("tipo_rota")]
        public string TipoRota { get; set; } = "CIDADE";

        [SQLite.Column("cidade_origem")]
        [Postgrest.Attributes.Column("cidade_origem")]
        public string CidadeOrigem { get; set; }

        [SQLite.Column("cep_origem")]
        [Postgrest.Attributes.Column("cep_origem")]
        public string? CepOrigem { get; set; }

        [SQLite.Column("endereco_origem")]
        [Postgrest.Attributes.Column("endereco_origem")]
        public string? EnderecoOrigem { get; set; }

        [SQLite.Column("cidade_destino")]
        [Postgrest.Attributes.Column("cidade_destino")]
        public string CidadeDestino { get; set; }

        [SQLite.Column("cep_destino")]
        [Postgrest.Attributes.Column("cep_destino")]
        public string? CepDestino { get; set; }

        [SQLite.Column("endereco_destino")]
        [Postgrest.Attributes.Column("endereco_destino")]
        public string? EnderecoDestino { get; set; }

        [SQLite.Column("distancia_estimada_km")]
        [Postgrest.Attributes.Column("distancia_estimada_km")]
        public decimal DistanciaEstimadaKm { get; set; }

        [SQLite.Column("ativo")]
        [Postgrest.Attributes.Column("ativo")]
        public bool? Ativo { get; set; }

        [SQLite.Column("criado_em")]
        [Postgrest.Attributes.Column("criado_em")]
        public DateTime? CriadoEm { get; set; }

        [SQLite.Column("nome")]
        [Postgrest.Attributes.Column("nome")]
        public string? Nome { get; set; }

        [SQLite.Column("observacoes")]
        [Postgrest.Attributes.Column("observacoes")]
        public string? Observacoes { get; set; }
    }

}