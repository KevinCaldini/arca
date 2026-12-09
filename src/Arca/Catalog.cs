using System;
using System.Collections.Generic;
using System.Linq;

namespace Arca
{
    /// <summary>Tipos de documento (cor e ícone) e as categorias (pastas internas do cofre).</summary>
    public static class Catalog
    {
        public sealed class KindInfo
        {
            public string Key, Label, Glyph, Color, Category;
            /// <summary>Contas a pagar: só avisa antes de vencer, nunca depois (já foi paga).</summary>
            public bool Bill;
        }

        public sealed class KindEdit { public string Key { get; set; } public string Label { get; set; } public string Color { get; set; } }

        public sealed class CategoryInfo { public string Name, Glyph, Color; }

        public const string Pessoais = "Pessoais", Casa = "Casa", Carro = "Veículos", CarroAntigo = "Carro", Seguros = "Seguros", Educacao = "Educação", Viagens = "Viagens", Contas = "Contas",
            Garantias = "Garantias", Contratos = "Contratos", Saude = "Saúde", Trabalho = "Trabalho e impostos", Outros = "Outros";

        public static readonly List<CategoryInfo> Categories = new()
        {
            new() { Name = Pessoais, Glyph = "id", Color = "#4CC2FF" },
            new() { Name = Casa, Glyph = "casa", Color = "#6CCB5F" },
            new() { Name = Carro, Glyph = "carro", Color = "#60A5FA" },
            new() { Name = CarroAntigo, Glyph = "carro", Color = "#60A5FA" },
            new() { Name = Seguros, Glyph = "garantia", Color = "#FF8FB1" },
            new() { Name = Educacao, Glyph = "livro", Color = "#F2C94C" },
            new() { Name = Viagens, Glyph = "aviao", Color = "#4CC2FF" },
            new() { Name = Contas, Glyph = "boleto", Color = "#FFB04C" },
            new() { Name = Garantias, Glyph = "garantia", Color = "#FF8FB1" },
            new() { Name = Contratos, Glyph = "contrato", Color = "#C9A0FF" },
            new() { Name = Saude, Glyph = "saude", Color = "#FF7A7A" },
            new() { Name = Trabalho, Glyph = "trabalho", Color = "#2DD4BF" },
            new() { Name = Outros, Glyph = "outro", Color = "#B8B8B8" },
        };

        public static readonly List<KindInfo> Kinds = new()
        {
            new() { Key = "rg", Label = "RG", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "cnh", Label = "CNH", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "cpf", Label = "CPF", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "passaporte", Label = "Passaporte", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "certidao", Label = "Certidão", Glyph = "escritura", Color = "#F2C94C", Category = Pessoais },
            new() { Key = "titulo", Label = "Título de eleitor", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "reservista", Label = "Reservista", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "sus", Label = "Cartão do SUS", Glyph = "id", Color = "#FF7A7A", Category = Pessoais },
            new() { Key = "pis", Label = "PIS / NIS", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "conselho", Label = "Carteira profissional", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "estrangeiro", Label = "RNM / RNE", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "estudante", Label = "Carteira de estudante", Glyph = "id", Color = "#F2C94C", Category = Pessoais },
            new() { Key = "docpessoal", Label = "Documento pessoal", Glyph = "id", Color = "#4CC2FF", Category = Pessoais },
            new() { Key = "curso", Label = "Certificado de curso", Glyph = "livro", Color = "#F2C94C", Category = Educacao },
            new() { Key = "escolar", Label = "Documento escolar", Glyph = "livro", Color = "#F2C94C", Category = Educacao },
            new() { Key = "diploma", Label = "Diploma", Glyph = "escritura", Color = "#F2C94C", Category = Pessoais },
            new() { Key = "comprovante", Label = "Comprovante de residência", Glyph = "casa", Color = "#6CCB5F", Category = Casa, Bill = true },
            new() { Key = "iptu", Label = "IPTU", Glyph = "boleto", Color = "#FFB04C", Category = Casa, Bill = true },
            new() { Key = "condominio", Label = "Condomínio", Glyph = "boleto", Color = "#FFB04C", Category = Casa, Bill = true },
            new() { Key = "escritura", Label = "Escritura", Glyph = "escritura", Color = "#F2C94C", Category = Casa },
            new() { Key = "contrato", Label = "Contrato", Glyph = "contrato", Color = "#C9A0FF", Category = Contratos },
            new() { Key = "boleto", Label = "Boleto", Glyph = "boleto", Color = "#FFB04C", Category = Contas, Bill = true },
            new() { Key = "ipva", Label = "IPVA", Glyph = "boleto", Color = "#FFB04C", Category = Carro, Bill = true },
            new() { Key = "crlv", Label = "Documento do veículo", Glyph = "carro", Color = "#60A5FA", Category = Carro },
            new() { Key = "multa", Label = "Multa", Glyph = "carro", Color = "#FF7A7A", Category = Carro, Bill = true },
            new() { Key = "pagamento", Label = "Comprovante de pagamento", Glyph = "boleto", Color = "#6CCB5F", Category = Contas },
            new() { Key = "extrato", Label = "Extrato bancário", Glyph = "nota", Color = "#60A5FA", Category = Contas },
            new() { Key = "notafiscal", Label = "Nota fiscal", Glyph = "nota", Color = "#2DD4BF", Category = Garantias },
            new() { Key = "garantia", Label = "Garantia", Glyph = "garantia", Color = "#FF8FB1", Category = Garantias },
            new() { Key = "apolice", Label = "Seguro", Glyph = "garantia", Color = "#FF8FB1", Category = Seguros },
            new() { Key = "saude", Label = "Saúde", Glyph = "saude", Color = "#FF7A7A", Category = Saude },
            new() { Key = "trabalho", Label = "Trabalho", Glyph = "trabalho", Color = "#2DD4BF", Category = Trabalho },
            new() { Key = "imposto", Label = "Imposto de renda", Glyph = "nota", Color = "#2DD4BF", Category = Trabalho },
            new() { Key = "outro", Label = "Documento", Glyph = "outro", Color = "#B8B8B8", Category = Outros },
        };

        /// <summary>Tipos criados ou editados pela pessoa (vem do índice do cofre).</summary>
        public static List<KindEdit> Custom = new();

        /// <summary>Cores que dá para escolher para um tipo (sem cor personalizada).</summary>
        public static readonly string[] Palette =
        {
            "#4CC2FF", "#22D3EE", "#60A5FA", "#3B82F6", "#818CF8", "#A78BFA", "#C9A0FF", "#E879F9", "#FF8FB1", "#FB7185",
            "#FF7A7A", "#FB923C", "#FFB04C", "#F2C94C", "#A3E635", "#6CCB5F", "#34D399", "#2DD4BF", "#D6B48A", "#B8B8B8",
        };

        public static KindInfo Kind(string key)
        {
            var b = Kinds.FirstOrDefault(k => k.Key == key);
            var c = Custom?.FirstOrDefault(k => k.Key == key);
            if (c != null)
                return b == null
                    ? new KindInfo { Key = c.Key, Label = c.Label, Color = c.Color ?? "#B8B8B8", Glyph = "notas", Category = Outros }
                    : new KindInfo { Key = b.Key, Label = string.IsNullOrWhiteSpace(c.Label) ? b.Label : c.Label, Color = c.Color ?? b.Color, Glyph = b.Glyph, Category = b.Category, Bill = b.Bill };
            return b ?? Kind("outro");
        }

        /// <summary>Todos os tipos: os do Arca (com as edições) e os criados à mão.</summary>
        public static List<KindInfo> AllKinds() =>
            Kinds.Select(k => Kind(k.Key)).Concat((Custom ?? new()).Where(c => Kinds.All(k => k.Key != c.Key)).Select(c => Kind(c.Key))).ToList();

        public static bool IsBuiltIn(string key) => Kinds.Any(k => k.Key == key);

        // subpastas: "Veículos/Moto" = pasta Moto dentro de Veículos
        public static string Top(string cat) => (cat ?? Outros).Split('/')[0];
        public static string Leaf(string cat) { var p = (cat ?? Outros).Split('/'); return p[^1]; }
        public static string Disp(string cat) => (cat ?? Outros).Replace("/", " › ");
        public static bool Under(string docCat, string cat) => docCat == cat || (docCat != null && docCat.StartsWith(cat + "/"));
        public static string CleanName(string name) => name.Replace('/', '-').Replace('\\', '-').Replace('|', '-').Trim();

        public static CategoryInfo Category(string name)
        {
            if (name != null && name.Contains('/'))
            {
                var top = Category(Top(name));
                return new CategoryInfo { Name = name, Glyph = "pasta", Color = top.Color };
            }
            return CategoryBase(name);
        }

        static CategoryInfo CategoryBase(string name) =>
            Categories.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? new CategoryInfo { Name = name, Glyph = "pasta", Color = "#F2B532" };

        public static int CategoryOrder(string name)
        {
            int i = Categories.FindIndex(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? 100 : i;
        }
    }
}
