using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Arca
{
    /// <summary>
    /// Dá um nome ao documento pelo que está escrito nele: "o que é – detalhe – período".
    /// Nunca usa o nome da pessoa (o arquivo já fica na pasta dela).
    /// O período é o ano ou mês a que o documento se refere, não o vencimento.
    /// </summary>
    public static class Namer
    {
        const string Sep = " – ";
        static readonly CultureInfo PtBr = new("pt-BR");

        static Regex R(string p) => new(p, RegexOptions.Compiled | RegexOptions.CultureInvariant);

        static readonly string[] MonthNames = { "janeiro", "fevereiro", "marco", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro" };
        static readonly string[] MonthShort = { "jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez" };
        static readonly string[] MonthDisplay = { "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro" };

        const string MonthAlt = "janeiro|fevereiro|marco|abril|maio|junho|julho|agosto|setembro|outubro|novembro|dezembro|jan|fev|mar|abr|mai|jun|jul|ago|set|out|nov|dez";
        const string RefLabel = @"(?<![a-z])(?:mes de referencia|mes referencia|mes/ano de referencia|referencia|referente a|ref\.?|competencia|mes/ano|periodo de apuracao|periodo|consumo de)";

        static readonly Regex RefNumRe = R(RefLabel + @"\s*[:\-]?\s*(?:\d{2}/)?(\d{1,2})\s*[/\-.]\s*((?:19|20)\d{2})(?!\d)");
        static readonly Regex RefNameRe = R(RefLabel + @"\s*[:\-]?\s*(" + MonthAlt + @")[a-z]*\.?\s*(?:/|-|de|\s)\s*((?:19|20)?\d{2})(?!\d)");
        static readonly Regex DateRe = R(@"(\d{2})[/.\-](\d{2})[/.\-]((?:19|20)\d{2})");

        public static string MonthText(DateTime d) => MonthDisplay[d.Month - 1] + " " + d.Year;

        static DateTime? Date(Match m, int dg = 1, int mg = 2, int yg = 3)
        {
            if (!int.TryParse(m.Groups[dg].Value, out var d) || !int.TryParse(m.Groups[mg].Value, out var mo) || !int.TryParse(m.Groups[yg].Value, out var y)) return null;
            if (y < 1950 || y > 2100 || mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) return null;
            return new DateTime(y, mo, d);
        }

        static int MonthOf(string s)
        {
            s = s.TrimEnd('.');
            for (int i = 0; i < 12; i++) if (s == MonthNames[i] || s == MonthShort[i] || s.StartsWith(MonthShort[i]) && MonthNames[i].StartsWith(s)) return i + 1;
            return 0;
        }

        /// <summary>Mês de referência/competência escrito no documento.</summary>
        static DateTime? RefMonth(string nt)
        {
            foreach (Match m in RefNumRe.Matches(nt))
            {
                int mo = int.Parse(m.Groups[1].Value), y = int.Parse(m.Groups[2].Value);
                if (mo >= 1 && mo <= 12 && y >= 1990 && y <= 2100) return new DateTime(y, mo, 1);
            }
            foreach (Match m in RefNameRe.Matches(nt))
            {
                int mo = MonthOf(m.Groups[1].Value);
                int y = int.Parse(m.Groups[2].Value); if (y < 100) y += 2000;
                if (mo > 0 && y >= 1990 && y <= 2100) return new DateTime(y, mo, 1);
            }
            return null;
        }

        /// <summary>Primeira data logo depois de uma palavra-chave.</summary>
        static DateTime? DateAfter(string nt, string keyword, int window = 60, bool latest = false)
        {
            DateTime? best = null;
            foreach (Match k in Regex.Matches(nt, keyword))
            {
                var seg = nt.Substring(k.Index, Math.Min(window, nt.Length - k.Index));
                foreach (Match m in DateRe.Matches(seg))
                {
                    var dt = Date(m);
                    if (dt == null) continue;
                    if (!latest) return dt;
                    if (best == null || dt > best) best = dt;
                }
            }
            return best;
        }

        /// <summary>Ano escrito logo depois de uma palavra-chave ("exercício 2024", "IPTU 2024").</summary>
        static int? YearAfter(string nt, string keyword, int window = 30)
        {
            foreach (Match k in Regex.Matches(nt, keyword))
            {
                var seg = nt.Substring(k.Index + k.Length, Math.Min(window, nt.Length - k.Index - k.Length));
                var m = Regex.Match(seg, @"^[\s:\-/de]*((?:19|20)\d{2})(?!\d)");
                if (m.Success) return int.Parse(m.Groups[1].Value);
            }
            return null;
        }

        static bool Has(string nt, string re) => Regex.IsMatch(nt, re);

        static string First(string nt, params (string re, string name)[] opts)
        {
            foreach (var (re, name) in opts) if (Regex.IsMatch(nt, re)) return name;
            return null;
        }

        static readonly (string re, string name)[] Insurers =
        {
            (@"suhai", "Suhai"), (@"porto seguro|porto seguros|(^|\W)porto(\W|$)", "Porto Seguro"), (@"azul seguros|azul cia", "Azul Seguros"), (@"itau seguros", "Itaú Seguros"),
            (@"bradesco (auto|seguros|vida)", "Bradesco Seguros"), (@"sul ?america", "SulAmérica"), (@"allianz", "Allianz"), (@"tokio marine", "Tokio Marine"),
            (@"(^|\W)hdi(\W|$)", "HDI"), (@"mapfre", "Mapfre"), (@"yelum", "Yelum"), (@"liberty", "Liberty"), (@"zurich", "Zurich"), (@"sompo", "Sompo"),
            (@"youse", "Youse"), (@"caixa seguradora|caixa seguros|caixa vida", "Caixa Seguradora"), (@"(^|\W)pier(\W|$)", "Pier"), (@"metlife", "MetLife"),
            (@"prudential", "Prudential"), (@"icatu", "Icatu"), (@"mitsui", "Mitsui Sumitomo"), (@"generali", "Generali"), (@"sancor", "Sancor"),
            (@"bb seguros|brasilseg|brasil seguros", "BB Seguros"), (@"santander seguros|zurich santander", "Santander Seguros"), (@"mag seguros|mongeral", "MAG Seguros"),
            (@"(^|\W)justos(\W|$)", "Justos"), (@"ezze", "Ezze"), (@"aliro", "Aliro"), (@"tokio", "Tokio Marine"),
        };

        static readonly (string re, string name)[] Utilities =
        {
            (@"enel", "Enel"), (@"cpfl", "CPFL"), (@"cemig", "Cemig"), (@"copel", "Copel"), (@"neoenergia", "Neoenergia"), (@"coelba", "Coelba"), (@"celesc", "Celesc"),
            (@"equatorial", "Equatorial"), (@"energisa", "Energisa"), (@"elektro", "Elektro"), (@"light s\.?a|(^|\W)light(\W|$)", "Light"), (@"edp", "EDP"), (@"rge(\W|$)", "RGE"),
            (@"sabesp", "Sabesp"), (@"cedae", "Cedae"), (@"aguas do rio", "Águas do Rio"), (@"copasa", "Copasa"), (@"sanepar", "Sanepar"), (@"embasa", "Embasa"), (@"compesa", "Compesa"),
            (@"caesb", "Caesb"), (@"corsan", "Corsan"), (@"casan", "Casan"), (@"comgas", "Comgás"), (@"naturgy", "Naturgy"),
            (@"(^|\W)vivo(\W|$)|telefonica", "Vivo"), (@"(^|\W)claro(\W|$)", "Claro"), (@"(^|\W)tim(\W|$)", "TIM"), (@"(^|\W)oi(\W|$)", "Oi"), (@"(^|\W)net(\W|$)", "NET"),
        };

        static readonly (string re, string name)[] Stores =
        {
            (@"magazine luiza|magalu", "Magazine Luiza"), (@"casas bahia", "Casas Bahia"), (@"americanas", "Americanas"), (@"amazon", "Amazon"), (@"mercado livre|mercadolivre", "Mercado Livre"),
            (@"kabum", "KaBuM"), (@"fast shop", "Fast Shop"), (@"leroy merlin", "Leroy Merlin"), (@"carrefour", "Carrefour"), (@"pichau", "Pichau"), (@"terabyte", "Terabyte"),
            (@"(^|\W)dell(\W|$)", "Dell"), (@"samsung", "Samsung"), (@"apple", "Apple"), (@"lenovo", "Lenovo"), (@"(^|\W)lg(\W|$)", "LG"), (@"motorola", "Motorola"), (@"xiaomi", "Xiaomi"),
            (@"submarino", "Submarino"), (@"shoptime", "Shoptime"), (@"ponto frio|pontofrio", "Ponto"), (@"extra\.com|lojas extra", "Extra"), (@"shopee", "Shopee"), (@"decathlon", "Decathlon"),
            (@"tok ?& ?stok|tok stok", "Tok&Stok"), (@"madeira ?madeira", "MadeiraMadeira"), (@"electrolux", "Electrolux"), (@"brastemp", "Brastemp"), (@"consul", "Consul"),
            (@"honda", "Honda"), (@"yamaha", "Yamaha"),
        };

        static readonly Regex PlateRe = new(@"\b([A-Z]{3})-?(\d[A-Z0-9]\d{2})\b", RegexOptions.Compiled);

        static string Plate(string text)
        {
            var m = PlateRe.Match(text ?? "");
            return m.Success ? m.Groups[1].Value + m.Groups[2].Value : null;
        }

        /// <summary>Nome de empresa depois de um rótulo ("Beneficiário: XPTO LTDA").</summary>
        static string CompanyAfter(string text, string label)
        {
            var m = Regex.Match(text ?? "", @"(?im)(?:^|[\s:])(?:" + label + @")(?![A-Za-zÀ-ÿ])\s*[:\-–]?\s*(?:\r?\n\s*)?([A-Za-zÀ-ÿ0-9&'.,\- ]{3,80})");
            if (!m.Success) return null;
            return CleanCompany(m.Groups[1].Value);
        }

        public static string CleanCompany(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = Regex.Replace(s, @"(?i)\s*(cnpj|cpf|ag[eê]ncia|c[oó]digo|endere[cç]o|rua|av\.|avenida|\d{2}\.\d{3}).*$", "");
            s = Regex.Replace(s, @"(?i)[\s,.\-]*\b(ltda|s\.?\s?/?a\.?|eireli|me|epp|cia\.?|companhia|com[eé]rcio( de)?|ind[uú]stria( e)?)\b\.?", " ");
            s = Regex.Replace(s, @"[\s,.\-]+$", "");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (s.Length < 3 || !s.Any(char.IsLetter)) return null;
            if (s.Length > 32) { var cut = s.Substring(0, 32); var sp = cut.LastIndexOf(' '); s = sp > 12 ? cut.Substring(0, sp) : cut; }
            s = Classifier.TitleIfUpper(s);
            // siglas curtas ficam em maiúsculas (CPFL, BRB)
            return string.Join(" ", s.Split(' ').Select(w => w.Length <= 4 && w.Length >= 2 && w.All(char.IsLetter) && !Particle(w) && (w.ToUpperInvariant() == w || Classifier.Norm(w) is "brb" or "bb") ? w.ToUpperInvariant() : w));
        }

        static bool Particle(string w) => Classifier.Norm(w) is "da" or "de" or "do" or "das" or "dos" or "e";

        static string Join(params string[] parts) => string.Join(Sep, parts.Where(p => !string.IsNullOrWhiteSpace(p)));

        /// <summary>Último ano escrito como data no documento (assinatura costuma ficar no fim).</summary>
        static int? SignYear(string nt)
        {
            var dates = DateRe.Matches(nt).Select(m => Date(m)).Where(d => d != null && d <= DateTime.Today.AddYears(1)).ToList();
            return dates.Count == 0 ? null : dates[^1].Value.Year;
        }

        static DateTime? FirstDate(string nt, string excludeAfter = @"nascimento|nasc\.")
        {
            foreach (Match m in DateRe.Matches(nt))
            {
                var before = nt.Substring(Math.Max(0, m.Index - 25), Math.Min(25, m.Index));
                if (Regex.IsMatch(before, excludeAfter)) continue;
                var d = Date(m);
                if (d != null && d <= DateTime.Today.AddDays(31)) return d;
            }
            return null;
        }

        /// <summary>Título sem extensão, ou null quando não dá para saber (mantém o nome do arquivo).</summary>
        public static string Build(string kind, string text, string fileName = null)
        {
            try { return Fix(BuildCore(kind, text ?? "", fileName ?? "")); }
            catch { return null; }
        }

        static string Fix(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            s = Regex.Replace(s, @"\s+", " ").Trim().TrimEnd('.');
            if (s.Length > 90) s = s.Substring(0, 90).TrimEnd();
            return s.Length == 0 ? null : char.ToUpper(s[0], PtBr) + s.Substring(1);
        }

        static string BuildCore(string kind, string text, string fileName)
        {
            var nt = Classifier.Norm(text);
            if (nt.Length > 15000) nt = nt.Substring(0, 15000);
            var nf = Classifier.Norm(System.IO.Path.GetFileNameWithoutExtension(fileName)).Replace('_', ' ');
            var all = nt + " \n " + nf;
            DateTime? refm = RefMonth(nt);

            switch (kind)
            {
                case "rg": return Has(all, "identidade nacional|(^|\\W)cin(\\W|$)") ? "Carteira de identidade (CIN)" : "RG";
                case "cnh": return Has(all, "cnh digital|cnh-e") ? "CNH digital" : "CNH";
                case "cpf": return Has(nt, "situacao cadastral|comprovante de inscricao") ? "CPF – comprovante de situação cadastral" : "CPF";
                case "passaporte": { var y = DateAfter(nt, @"data de expedicao|date of issue|expedicao", 60); return Join("Passaporte", y?.Year.ToString()); }
                case "reservista":
                    return First(all, (@"dispensa de incorporacao|(^|\W)cdi(\W|$)", "Certificado de dispensa de incorporação"), (@"alistamento", "Certificado de alistamento militar")) ?? "Certificado de reservista";
                case "sus": return "Cartão do SUS";
                case "pis": return "PIS (NIS)";
                case "conselho":
                    return First(all, (@"ordem dos advogados|(^|\W)oab(\W|$)", "Carteira da OAB"), (@"medicina|(^|\W)crm(\W|$)", "Carteira do CRM"), (@"engenharia|(^|\W)crea(\W|$)", "Carteira do CREA"),
                        (@"enfermagem|coren", "Carteira do COREN"), (@"contabilidade|(^|\W)crc(\W|$)", "Carteira do CRC"), (@"odontologia|(^|\W)cro(\W|$)", "Carteira do CRO"),
                        (@"psicologia|(^|\W)crp(\W|$)", "Carteira do CRP"), (@"corretores|creci", "Carteira do CRECI")) ?? "Carteira profissional";
                case "estrangeiro": return Has(all, "migratorio|crnm|rnm") ? "Carteira de Registro Nacional Migratório" : "RNE";
                case "estudante": { var y = DateAfter(nt, @"validade|valido ate", 40)?.Year ?? YearAfter(nt, @"validade|valido ate|ano"); return Join("Carteira de estudante", y?.ToString()); }
                case "docpessoal": return Has(all, "funcional") ? "Carteira funcional" : null;
                case "titulo": return Has(all, "e-?titulo") ? "Título de eleitor (e-Título)" : "Título de eleitor";

                case "certidao":
                {
                    (string, string)[] kinds = { (@"nascimento", "Certidão de nascimento"), (@"casamento", "Certidão de casamento"), (@"obito", "Certidão de óbito"),
                        (@"negativa", "Certidão negativa"), (@"uniao estavel", "Certidão de união estável"), (@"antecedentes criminais", "Certidão de antecedentes criminais") };
                    var t = First(nt, kinds.Select(k => (@"certidao (de |negativa)?(inteiro teor de )?" + k.Item1, k.Item2)).ToArray())
                        ?? First(nf, kinds) ?? First(nt, kinds.Skip(1).ToArray()) ?? "Certidão";
                    if (t == "Certidão de nascimento" || t == "Certidão") return t;
                    var d = DateAfter(nt, @"data do (casamento|obito|registro)|emitida em|emissao", 50);
                    return Join(t, d?.Year.ToString());
                }

                case "curso":
                {
                    var c = Regex.Match(text, @"(?i)(?:curso(?: livre)?(?: de| em)?|treinamento(?: de| em)?|workshop(?: de)?|forma[çc][ãa]o(?: em)?)\s*[:\-–""“]?\s*([A-Za-zÀ-ÿ0-9&+#' ]{3,50}?)\s*[""”]?(?:[,.\n]|,? com carga| com dura| realizado| ministrado| promovido| oferecido| no per| de \d| em \d)");
                    string nome = null;
                    if (c.Success)
                    {
                        nome = c.Groups[1].Value.Trim();
                        if (Regex.IsMatch(Classifier.Norm(nome), @"^(de|do|da|em|com|e|o|a|no|na)$|carga horaria")) nome = null;
                        else nome = Classifier.TitleIfUpper(nome);
                    }
                    var y = DateAfter(nt, @"conclusao|concluido em|realizado|emitido em|emissao|data", 50)?.Year ?? SignYear(nt);
                    if (nome == null) return null;   // mantém o nome do arquivo, que costuma dizer o curso
                    return Join("Certificado", nome, y?.ToString());
                }

                case "diploma":
                {
                    var t = First(all, (@"historico escolar", "Histórico escolar"), (@"certificado de conclusao", "Certificado de conclusão")) ?? "Diploma";
                    var curso = Regex.Match(text, @"(?i)(?:curso de|bacharel(?:ado)? em|licenciatura em|tecn[óo]logo em|gradua[çc][ãa]o em|p[óo]s-gradua[çc][ãa]o em|mba em)\s+([A-Za-zÀ-ÿ ]{3,40}?)(?:[,.\n]| na | pela | conferido)");
                    var y = YearAfter(nt, @"conclusao|colacao de grau|concluido em") ?? DateAfter(nt, @"conclusao|colacao de grau|expedido em|expedicao", 60)?.Year;
                    string c = curso.Success ? ToTitle(curso.Groups[1].Value.Trim().ToLower(PtBr)) : null;
                    return Join(t, c, y?.ToString());
                }

                case "comprovante":
                {
                    var tipo = First(all, (@"energia eletrica|kwh|conta de (luz|energia)|enel|cpfl|cemig|copel|neoenergia|coelba|celesc|equatorial|energisa|elektro|light", "Conta de luz"),
                        (@"saneamento|(fatura|conta) de agua|agua e esgoto|sabesp|cedae|copasa|sanepar|embasa|compesa|caesb|corsan|casan", "Conta de água"),
                        (@"comgas|naturgy|gas canalizado|conta de gas", "Conta de gás"),
                        (@"internet|banda larga|fibra|telefone|telefonia|celular|(^|\W)(vivo|claro|tim|oi|net)(\W|$)", "Conta de internet e telefone"));
                    var forn = First(all, Utilities);
                    var mes = refm ?? DateAfter(nt, @"vencimento|(^|\W)venc\.?\W", 40)?.AddMonths(-1);
                    if (tipo == null) return Join("Comprovante de residência", forn, mes != null ? MonthText(mes.Value) : null);
                    return Join(tipo, forn, mes != null ? MonthText(mes.Value) : null);
                }

                case "iptu":
                {
                    var y = YearAfter(nt, @"iptu|exercicio|imposto predial e territorial urbano") ?? DateAfter(nt, @"vencimento", 40)?.Year;
                    var p = Regex.Match(nt, @"(?:parcela|cota)\s*(?:n[o.]*\s*)?(\d{1,2})\s*(?:/|de)\s*(\d{1,2})");
                    var unica = Has(nt, @"cota unica|parcela unica");
                    string parc = p.Success ? $"parcela {int.Parse(p.Groups[1].Value)} de {int.Parse(p.Groups[2].Value)}" : unica ? "cota única" : null;
                    return Join("IPTU" + (y != null ? " " + y : ""), parc);
                }

                case "condominio":
                {
                    var nome = Regex.Match(text, @"(?i)(condom[ií]nio\s+(?:edif[ií]cio|residencial|do edif[ií]cio|edif\.)?\s*[A-Za-zÀ-ÿ0-9' ]{3,30})");
                    var mes = refm ?? DateAfter(nt, @"vencimento", 40);
                    string n = null;
                    if (nome.Success)
                    {
                        n = CleanCompany(Regex.Replace(nome.Groups[1].Value, @"(?i)\s+(cnpj|vencimento|valor|unidade|apto|bloco).*$", ""));
                        if (n != null && Classifier.Norm(n).Trim() == "condominio") n = null;
                    }
                    return Join(n ?? "Condomínio", mes != null ? MonthText(mes.Value) : null);
                }

                case "escritura":
                {
                    var t = First(nt, (@"compra e venda", "Escritura de compra e venda"), (@"doacao", "Escritura de doação"), (@"inventario|partilha", "Escritura de inventário"))
                        ?? (Has(all, "matricula") && !Has(nt, "escritura") ? "Matrícula do imóvel" : "Escritura");
                    var addr = Address(text);
                    var y = DateAfter(nt, @"lavrad[ao]|aos .{0,40}dias|data", 80)?.Year ?? SignYear(nt);
                    return Join(t, addr, y?.ToString());
                }

                case "contrato":
                {
                    var t = First(all, (@"locacao|aluguel|locador|locatari", "Contrato de aluguel"), (@"financiamento", "Contrato de financiamento"),
                        (@"compra e venda", "Contrato de compra e venda"), (@"prestacao de servicos?", "Contrato de prestação de serviços"),
                        (@"contrato de trabalho|contrato de experiencia|ctps", "Contrato de trabalho"), (@"emprestimo|credito pessoal|consignado", "Contrato de empréstimo"),
                        (@"matricula|mensalidade|ano letivo", "Contrato escolar"), (@"plano de saude", "Contrato do plano de saúde"),
                        (@"internet|telefonia|fibra", "Contrato de internet")) ?? "Contrato";
                    string det = null;
                    if (t == "Contrato de aluguel" || t == "Contrato de compra e venda") det = Address(text);
                    if (t == "Contrato de financiamento")
                        det = Has(nt, @"imovel|imobiliario") ? "imóvel" : Has(nt, @"motocicleta|(^|\W)moto(\W|$)") ? "moto" : Has(nt, @"veiculo|automovel") ? "veículo" : null;
                    var y = DateAfter(nt, @"inicio|vigencia|a partir de|com inicio em", 70)?.Year ?? SignYear(nt);
                    return Join(t, det, y?.ToString());
                }

                case "boleto":
                {
                    var ben = CompanyAfter(text, @"benefici[aá]rio|cedente|favorecido");
                    if (ben != null && Classifier.Norm(ben).Contains("pagador")) ben = null;
                    var mes = refm ?? DateAfter(nt, @"vencimento|(^|\W)venc\.?\W", 40);
                    var t = First(nt, (@"mensalidade", "Mensalidade"), (@"fatura do cartao|cartao de credito", "Fatura do cartão"), (@"parcela", "Parcela")) ?? "Boleto";
                    return Join(t, ben, mes != null ? MonthText(mes.Value) : null);
                }

                case "ipva":
                {
                    var y = YearAfter(nt, @"ipva|exercicio|licenciamento") ?? DateAfter(nt, @"vencimento", 40)?.Year;
                    var t = Has(all, "ipva") ? "IPVA" : "Licenciamento";
                    var p = Regex.Match(nt, @"(?:parcela|cota)\s*(?:n[o.]*\s*)?(\d{1,2})\s*(?:/|de)\s*(\d{1,2})");
                    return Join(t + (y != null ? " " + y : ""), Plate(text), p.Success ? $"parcela {int.Parse(p.Groups[1].Value)} de {int.Parse(p.Groups[2].Value)}" : Has(nt, "cota unica") ? "cota única" : null);
                }

                case "crlv":
                {
                    var veic = Has(nt, @"motocicleta|motoneta|ciclomotor|(^|\W)moto(\W|$)") ? "Documento da moto" : "Documento do carro";
                    var y = YearAfter(nt, @"exercicio") ?? DateAfter(nt, @"data|emissao", 40)?.Year;
                    return Join(veic + " (CRLV)", Plate(text), y?.ToString());
                }

                case "notafiscal":
                {
                    var loja = First(all, Stores) ?? CompanyAfter(text, @"raz[aã]o social|emitente|nome/raz[aã]o social|identifica[cç][aã]o do emitente");
                    if (loja != null && Regex.IsMatch(Classifier.Norm(loja), @"^(danfe|documento|nota|destinat|recebemos)")) loja = null;
                    var d = DateAfter(nt, @"data de emissao|emissao|dt\. ?emissao", 50) ?? FirstDate(nt);
                    return Join("Nota fiscal", loja, d != null ? MonthText(d.Value) : null);
                }

                case "garantia":
                {
                    var loja = First(all, Stores);
                    var d = DateAfter(nt, @"data da compra|data de compra|emissao|data", 40);
                    return Join(Has(nt, "garantia estendida") ? "Garantia estendida" : "Garantia", loja, d?.Year.ToString());
                }

                case "apolice":
                {
                    bool moto = Has(all, @"motocicleta|motoneta|scooter|(^|\W)motos?(\W|$)|cilindrada");
                    bool carro = Has(all, @"automovel|seguro auto|auto ?seguro|veiculo|(^|\W)carros?(\W|$)|placa|chassi|fipe");
                    string t =
                        Has(all, @"seguro viagem|assistencia viagem") ? "Seguro viagem" :
                        moto ? "Seguro da moto" :
                        carro ? "Seguro do carro" :
                        Has(all, @"residencial|residencia|imovel|incendio") ? "Seguro residencial" :
                        Has(all, @"seguro de vida|vida em grupo|vida individual|morte acidental") ? "Seguro de vida" :
                        Has(all, @"seguro saude|plano de saude|odontolog") ? "Seguro saúde" :
                        Has(all, @"celular|smartphone|aparelho|portateis") ? "Seguro do celular" :
                        Has(all, @"fianca|locaticia") ? "Seguro fiança" : "Seguro";
                    var seg = First(all, Insurers) ?? CompanyAfter(text, @"seguradora");
                    var start = DateAfter(nt, @"vigencia|inicio de vigencia|vigencia do seguro|periodo de vigencia", 90);
                    var y = start?.Year ?? SignYear(nt);
                    var tipoDoc = Has(nt, @"proposta de seguro") && !Has(nt, "apolice") ? "proposta" : Has(nt, @"endosso") ? "endosso" : null;
                    return Join(t, seg, y?.ToString(), tipoDoc);
                }

                case "saude":
                {
                    var t = First(all, (@"carteira de vacinacao|cartao de vacina|vacinacao", "Carteira de vacinação"), (@"atestado", "Atestado médico"),
                        (@"receituario|receita medica|prescricao|(^|\W)receita(\W|$)", "Receita médica"),
                        (@"plano de saude|carteirinha|unimed|amil|hapvida|notredame|bradesco saude|sulamerica saude", "Plano de saúde"),
                        (@"laudo", "Laudo"), (@"exame|resultado", "Exame")) ?? "Saúde";
                    string det = null;
                    if (t == "Exame" || t == "Laudo")
                        det = First(nt, (@"hemograma", "hemograma"), (@"colesterol|lipidograma", "colesterol"), (@"glicemia|glicose|hemoglobina glicada", "glicemia"),
                            (@"tsh|tireoide|tireoid", "tireoide"), (@"urina|eas(\W|$)|urocultura", "urina"), (@"ultrassom|ultrassonografia|ecografia", "ultrassom"),
                            (@"raio-?x|radiografia", "raio-x"), (@"ressonancia", "ressonância"), (@"tomografia", "tomografia"), (@"eletrocardiograma|(^|\W)ecg(\W|$)", "eletrocardiograma"),
                            (@"ecocardiograma", "ecocardiograma"), (@"mamografia", "mamografia"), (@"endoscopia", "endoscopia"), (@"covid|sars-cov", "covid"),
                            (@"vitamina d", "vitamina D"), (@"audiometria", "audiometria"), (@"oftalmo|acuidade visual", "vista"));
                    if (t == "Plano de saúde") det = First(all, (@"unimed", "Unimed"), (@"amil", "Amil"), (@"hapvida", "Hapvida"), (@"notredame", "NotreDame"), (@"bradesco saude", "Bradesco Saúde"), (@"sulamerica", "SulAmérica"), (@"porto saude", "Porto Saúde"));
                    if (t == "Carteira de vacinação") return t;
                    var d = DateAfter(nt, @"data da coleta|data do exame|data de realizacao|coletado em|realizado em|data do atendimento|data de emissao|emitido em|liberado em|data:", 40) ?? FirstDate(nt);
                    return Join(t, det, d != null ? (t == "Plano de saúde" ? d.Value.Year.ToString() : MonthText(d.Value)) : null);
                }

                case "trabalho":
                {
                    if (Has(all, @"holerite|contracheque|demonstrativo de pagamento|recibo de pagamento de salario"))
                    {
                        var mes = refm ?? DateAfter(nt, @"mes|periodo", 30);
                        var t = Has(nt, @"13o? salario|decimo terceiro") ? "Holerite do 13º" : Has(nt, @"ferias") && !Has(nt, @"salario base") ? "Recibo de férias" : "Holerite";
                        var emp = CompanyAfter(text, @"empregador|empresa|raz[aã]o social");
                        return Join(t, emp, mes != null ? (t == "Holerite do 13º" ? mes.Value.Year.ToString() : MonthText(mes.Value)) : null);
                    }
                    if (Has(all, @"termo de rescisao|rescisao")) return Join("Termo de rescisão", CompanyAfter(text, @"empregador|raz[aã]o social"), SignYear(nt)?.ToString());
                    if (Has(all, @"fgts")) { var d = FirstDate(nt); return Join("Extrato do FGTS", d != null ? MonthText(d.Value) : null); }
                    if (Has(all, @"carteira de trabalho|ctps")) return "Carteira de trabalho";
                    return null;
                }

                case "imposto":
                {
                    if (Has(nt, @"(^|\W)darf(\W|$)"))
                    {
                        var pa = DateAfter(nt, @"periodo de apuracao", 40);
                        var mes = refm ?? pa;
                        return Join("DARF", mes != null ? MonthText(mes.Value) : null);
                    }
                    if (Has(nt, @"informe de rendimentos|comprovante de rendimentos"))
                    {
                        var ab = YearAfter(nt, @"ano[- ]calendario|ano[- ]base|exercicio");
                        var fonte = CompanyAfter(text, @"fonte pagadora|nome empresarial|raz[aã]o social");
                        return Join("Informe de rendimentos", fonte, ab?.ToString());
                    }
                    var ex = YearAfter(nt, @"exercicio");
                    var cal = YearAfter(nt, @"ano[- ]calendario|ano[- ]base");
                    if (ex == null && cal != null) ex = cal + 1;
                    if (cal == null && ex != null) cal = ex - 1;
                    var nm = Has(nt, @"recibo de entrega") ? "Recibo do imposto de renda" : "Imposto de renda";
                    if (Has(nt, @"retificadora")) nm += " (retificadora)";
                    return ex != null ? $"{nm} {ex} (ano-base {cal})" : nm;
                }
            }
            return null;
        }

        static readonly Regex AddressRe = new(@"(?i)\b((?:rua|r\.|avenida|av\.|alameda|al\.|travessa|tv\.|estrada|rodovia|praça|praca)\s+[A-Za-zÀ-ÿ0-9'. ]{3,45}?)\s*,?\s*(?:n[º°o.]*\s*)?(\d{1,5})\b", RegexOptions.Compiled);

        static string Address(string text)
        {
            var m = AddressRe.Match(text ?? "");
            if (!m.Success) return null;
            var street = Regex.Replace(m.Groups[1].Value, @"\s+", " ").Trim();
            street = Regex.Replace(street, @"^(?i:r\.)\s*", "Rua ");
            street = Regex.Replace(street, @"^(?i:av\.)\s*", "Av. ");
            return Classifier.TitleIfUpper(street) + ", " + m.Groups[2].Value;
        }

        static string ToTitle(string s)
        {
            var ti = PtBr.TextInfo;
            var parts = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++) if (!(i > 0 && Particle(parts[i]))) parts[i] = ti.ToTitleCase(parts[i]);
            return string.Join(" ", parts);
        }

        /// <summary>Nome com a extensão do arquivo, sem repetir outro da mesma pasta ("(2)", "(3)"...).</summary>
        public static string Unique(string title, string ext, Func<string, bool> taken)
        {
            var name = title + ext;
            int n = 2;
            while (taken(name)) name = $"{title} ({n++}){ext}";
            return name;
        }
    }
}
