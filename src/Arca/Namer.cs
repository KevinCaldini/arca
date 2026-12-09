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
            var m = Regex.Match(text ?? "", @"(?im)(?:^|[\s:])(?:" + label + @")(?![A-Za-zÀ-ÿ])\s*[:\-–]?\s*(?:\r?\n\s*)?([A-Za-zÀ-ÿ0-9&'.,/\- ]{3,80})");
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
        public static string Build(string kind, string text, string fileName = null, string person = null)
        {
            try
            {
                var t = Fix(BuildCore(kind, text ?? "", fileName ?? "", person));
                // tipo conhecido mas sem detalhe: se o nome do arquivo não diz nada ("Scanner_0012"), usa o tipo
                if (t == null && kind != null && kind != "outro" && FileSubject(fileName, text, person, null) == null) t = Catalog.Kind(kind).Label;
                return t;
            }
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

        static string BuildCore(string kind, string text, string fileName, string person)
        {
            var nt = Classifier.OcrFix(Classifier.Norm(text));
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
                    var school = School(text, fileName);
                    var fs = FileSubject(fileName, text, person, school);
                    var ts = CourseFromText(text);
                    // o texto ganha quando diz a mesma coisa com mais detalhe ("Hardware" → "Montagem e Manutenção de Hardware")
                    var subj = fs == null ? ts : ts != null && Classifier.Norm(ts).Contains(Classifier.Norm(fs)) && ts.Length > fs.Length ? ts : fs;
                    if (subj != null && school != null && Classifier.Norm(subj) == Classifier.Norm(school)) subj = null;
                    if (subj == null && school == null) return null;   // mantém o nome do arquivo
                    return Join("Certificado", subj, school);
                }

                case "diploma":
                {
                    var school = School(text, fileName);
                    if (Has(all, @"historico\s*escolar|historico (do aluno|academico)|(^|\W)historico(\W|$)"))
                    {
                        string nivel = null;
                        if (school == null) nivel = First(nt, (@"ensino medio|2o grau|segundo grau", "Ensino médio"), (@"ensino fundamental|1o grau|primeiro grau", "Ensino fundamental"), (@"graduacao|bacharelado|tecnologo|superior", "Graduação"), (@"ensino tecnico|curso tecnico", "Curso técnico"));
                        return Join("Histórico escolar", school ?? nivel);
                    }
                    if (Has(nt, @"certificado de conclusao do ensino medio|conclusao do ensino medio")) return Join("Certificado de conclusão do ensino médio", school);
                    if (Has(nt, @"certificado de conclusao do ensino fundamental|conclusao do ensino fundamental")) return Join("Certificado de conclusão do ensino fundamental", school);
                    var curso = Regex.Match(text, @"(?i)(?:curso superior de tecnologia em|curso superior de|curso t[ée]cnico em|curso de|bacharel(?:ado)? em|licenciatura em|tecn[óo]logo em|t[ée]cnico em|gradua[çc][ãa]o em|p[óo]s-gradua[çc][ãa]o em|especializa[çc][ãa]o em|mestrado em|doutorado em|mba em)\s+([A-Za-zÀ-ÿ ]{3,50}?)(?:[,.\n]| na | pela | conferido| no | da | do |$)");
                    string c = curso.Success ? ToTitle(curso.Groups[1].Value.Trim().ToLower(PtBr)) : FileSubject(fileName, text, person, school);
                    var t = Has(nt, @"(^|\W)mba(\W|$)") ? "Diploma de MBA" : Has(nt, @"pos-graduacao|especializacao") ? "Certificado de pós-graduação" : Has(nt, @"curso tecnico|tecnico em") ? "Diploma técnico" : "Diploma";
                    if (c != null && Classifier.Norm(c) == Classifier.Norm(t)) c = null;
                    return Join(t, c, school);
                }

                case "escolar":
                {
                    var t = First(nt, (@"declaracao de matricula|atestado de matricula|comprovante de matricula", "Declaração de matrícula"), (@"declaracao de escolaridade|atestado de escolaridade", "Declaração de escolaridade"),
                        (@"declaracao de frequencia|atestado de frequencia", "Declaração de frequência"), (@"declaracao de conclusao", "Declaração de conclusão"), (@"declaracao de transferencia|transferencia", "Declaração de transferência"),
                        (@"boletim", "Boletim escolar"), (@"ficha de matricula|requerimento de matricula|rematricula", "Ficha de matrícula")) ?? "Documento escolar";
                    var y = YearAfter(nt, @"ano letivo|ano|exercicio") ?? DateAfter(nt, @"emitid[ao] em|data|em", 40)?.Year ?? SignYear(nt);
                    return Join(t, School(text, fileName), y?.ToString());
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
                    var t = First(nt, (@"mensalidade", "Mensalidade"), (@"fatura do cartao|cartao de credito|fatura do seu cartao", "Fatura do cartão"), (@"parcela", "Parcela")) ?? "Boleto";
                    if (t == "Fatura do cartão") ben = First(all, Banks) ?? ben;
                    else if (ben == null) ben = First(nt, Banks);
                    return Join(t, ben, mes != null ? MonthText(mes.Value) : null);
                }

                case "multa":
                {
                    var d = DateAfter(nt, @"data da infracao|data/hora|data do cometimento|cometida em|data", 50);
                    var t = Has(nt, @"notificacao de penalidade") ? "Multa de trânsito (penalidade)" : Has(nt, @"notificacao de autuacao|auto de infracao") ? "Multa de trânsito (autuação)" : "Multa de trânsito";
                    var org = First(all, (@"(^|\W)der(\W|$)|departamento de estradas", "DER"), (@"(^|\W)prf(\W|$)|policia rodoviaria federal", "PRF"), (@"cet(\W|$)|companhia de engenharia de trafego", "CET"), (@"detran", "Detran"), (@"(^|\W)dnit(\W|$)", "DNIT"), (@"prefeitura", "Prefeitura"));
                    return Join(t, Plate(text) ?? org, d != null ? MonthText(d.Value) : null);
                }

                case "pagamento":
                {
                    var t = Has(all, @"(^|\W)pix(\W|$)") ? "Comprovante de Pix" : Has(nt, @"transferencia|\bted\b|\bdoc\b") ? "Comprovante de transferência" : Has(nt, @"recibo") ? "Recibo" : "Comprovante de pagamento";
                    var who = CompanyAfter(text, @"favorecido|destinat[aá]rio|recebedor|nome do recebedor|benefici[aá]rio|para|empresa|raz[aã]o social|recebi(?:mos)? de");
                    if (who != null && Regex.IsMatch(Classifier.Norm(who), @"^(o |a )?(valor|pagamento|conta|cpf|cnpj|chave|data|banco|instituicao)")) who = null;
                    var d = DateAfter(nt, @"data do pagamento|data da transferencia|pago em|realizad[ao] em|data", 40) ?? FirstDate(nt);
                    return Join(t, who ?? First(nt, Banks), d != null ? d.Value.ToString("dd-MM-yyyy") : null);
                }

                case "extrato":
                {
                    var d = refm ?? DateAfter(nt, @"periodo|de|data", 30) ?? FirstDate(nt);
                    var t = Has(nt, @"investimento|aplicac|cdb|tesouro") ? "Extrato de investimentos" : Has(nt, @"fgts") ? "Extrato do FGTS" : "Extrato bancário";
                    return Join(t, First(all, Banks), d != null ? MonthText(d.Value) : null);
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
                    if (Has(all, @"atestado de saude ocupacional|(^|\W)aso(\W|$)|exame (admissional|demissional|periodico)"))
                    {
                        var tp = First(nt, (@"admissional", "admissional"), (@"demissional", "demissional"), (@"periodico", "periódico"), (@"retorno ao trabalho", "retorno ao trabalho"), (@"mudanca de (funcao|risco)", "mudança de função"));
                        var emp = CompanyAfter(text, @"empresa|empregador|raz[aã]o social");
                        var dd = DateAfter(nt, @"data|emitido|realizado", 40) ?? FirstDate(nt);
                        return Join("ASO" + (tp != null ? " " + tp : ""), emp, dd?.Year.ToString());
                    }
                    if (Has(nt, @"solicitacao de exames?|pedido de exames?|guia sp/?sadt|requisicao de exames?|solicito"))
                    {
                        var dd = DateAfter(nt, @"data", 30) ?? FirstDate(nt);
                        return Join("Pedido de exame", HealthPlace(text), dd != null ? MonthText(dd.Value) : null);
                    }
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
                    var src = t == "Plano de saúde" ? null : HealthPlace(text);
                    if (det != null && src != null && t != "Exame" && t != "Laudo") return Join(t, det, src);
                    return Join(t, det ?? src, det != null ? src : null, d != null ? (t == "Plano de saúde" ? d.Value.Year.ToString() : MonthText(d.Value)) : null);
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
                    if (Has(all, @"seguro[- ]desemprego")) return Join("Seguro-desemprego", SignYear(nt)?.ToString());
                    if (Has(all, @"aviso de ferias|recibo de ferias")) { var d2 = DateAfter(nt, @"periodo de gozo|inicio|gozo", 50) ?? FirstDate(nt); return Join("Férias", CompanyAfter(text, @"empregador|empresa|raz[aã]o social"), d2?.Year.ToString()); }
                    if (Has(all, @"aviso previo")) return Join("Aviso prévio", CompanyAfter(text, @"empregador|empresa|raz[aã]o social"), SignYear(nt)?.ToString());
                    if (Has(all, @"declaracao de vinculo|carta de referencia|declaracao de trabalho")) return Join("Declaração de vínculo", CompanyAfter(text, @"empregador|empresa|raz[aã]o social"), SignYear(nt)?.ToString());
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

        static readonly (string re, string name)[] Banks =
        {
            (@"nubank|nu pagamentos", "Nubank"), (@"banco inter|(^|\W)inter s\.?a|bancointer", "Inter"), (@"(^|\W)c6( bank)?(\W|$)", "C6 Bank"), (@"itau|itaucard", "Itaú"), (@"bradesco|bradescard", "Bradesco"),
            (@"santander", "Santander"), (@"banco do brasil|ourocard|(^|\W)bb(\W|$)", "Banco do Brasil"), (@"caixa economica|(^|\W)caixa(\W|$)", "Caixa"), (@"mercado pago", "Mercado Pago"),
            (@"picpay", "PicPay"), (@"pagbank|pagseguro", "PagBank"), (@"sicoob", "Sicoob"), (@"sicredi", "Sicredi"), (@"(^|\W)neon(\W|$)", "Neon"), (@"banco pan|(^|\W)pan(\W|$)", "Banco Pan"),
            (@"btg", "BTG Pactual"), (@"xp investimentos|(^|\W)xp(\W|$)", "XP"), (@"banco original", "Banco Original"), (@"will bank", "Will Bank"), (@"porto bank|cartao porto", "Porto Bank"),
        };

        // ---------------- escola / curso / nome do arquivo ----------------

        /// <summary>Primeiros nomes das pessoas do cofre e da conta do Windows (para não usar nome de gente como assunto).</summary>
        public static HashSet<string> KnownFirstNames = new();

        public static void SetKnownNames(IEnumerable<string> names)
        {
            var set = new HashSet<string>();
            foreach (var n in names ?? Enumerable.Empty<string>())
            {
                var w = Classifier.Norm(n ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (w.Length > 0 && w[0].Length >= 3) set.Add(w[0]);
            }
            KnownFirstNames = set;
        }

        static readonly (string re, string name)[] Schools =
        {
            (@"no ?code ?start ?up", "NoCode StartUp"), (@"(^|\W)senai(\W|$)", "Senai"), (@"(^|\W)senac(\W|$)", "Senac"), (@"(^|\W)sebrae(\W|$)", "Sebrae"), (@"(^|\W)sesi(\W|$)", "Sesi"),
            (@"(^|\W)etec(\W|$)|escola tecnica estadual", "Etec"), (@"(^|\W)fatec(\W|$)|faculdade de tecnologia do estado", "Fatec"), (@"facens", "Facens"), (@"centro paula souza", "Centro Paula Souza"),
            (@"udemy", "Udemy"), (@"alura", "Alura"), (@"coursera", "Coursera"), (@"rocketseat", "Rocketseat"), (@"(^|\W)dio(\W|$)|digital innovation one", "DIO"),
            (@"fundacao bradesco|escola virtual", "Fundação Bradesco"), (@"(^|\W)fiap(\W|$)", "FIAP"), (@"mackenzie", "Mackenzie"), (@"(^|\W)puc(\W|$)|pontificia", "PUC"),
            (@"insper", "Insper"), (@"(^|\W)fgv(\W|$)|fundacao getulio vargas", "FGV"), (@"(^|\W)usp(\W|$)|universidade de sao paulo", "USP"), (@"unicamp", "Unicamp"), (@"unesp", "Unesp"),
            (@"(^|\W)unip(\W|$)|universidade paulista", "UNIP"), (@"uninove", "Uninove"), (@"estacio", "Estácio"), (@"anhanguera", "Anhanguera"), (@"unopar", "Unopar"), (@"cruzeiro do sul", "Cruzeiro do Sul"),
            (@"descomplica", "Descomplica"), (@"(^|\W)ciee(\W|$)", "CIEE"), (@"sest ?senat", "Sest Senat"), (@"hotmart", "Hotmart"), (@"(^|\W)ebac(\W|$)", "EBAC"), (@"(^|\W)impacta(\W|$)", "Impacta"),
            (@"google", "Google"), (@"microsoft", "Microsoft"), (@"(^|\W)aws(\W|$)|amazon web services", "AWS"), (@"cisco", "Cisco"), (@"(^|\W)ibm(\W|$)", "IBM"), (@"oracle", "Oracle"),
            (@"instituto federal|(^|\W)if[a-z]{1,3}(\W|$)", "Instituto Federal"), (@"(^|\W)senai cimatec", "Senai Cimatec"), (@"escola de saude|enap", "Enap"), (@"bubble\.io|bubble academy", "Bubble"),
        };

        /// <summary>De onde vem: escola, plataforma ou instituição (lista conhecida, rótulo "Escola:", "E.E. Prof. X", "Universidade X"...).</summary>
        static string School(string text, string fileName)
        {
            text ??= "";
            var all = Classifier.OcrFix(Classifier.Norm(text)) + " \n " + Classifier.Norm(System.IO.Path.GetFileNameWithoutExtension(fileName ?? "")).Replace('_', ' ');
            // rótulo: "Escola: E.E. Fulano", "Estabelecimento de ensino: ...", "Unidade escolar: ..."
            var lab = Regex.Match(text, @"(?im)(?:nome da escola|nome do estabelecimento|estabelecimento(?: de ensino)?|unidade escolar|unidade de ensino|institui[çc][ãa]o(?: de ensino)?|escola)\s*[:\-–]\s*([^\n\r]{4,60})");
            if (lab.Success) { var v = SchoolClean(lab.Groups[1].Value); if (v != null) return v; }
            // "E.E. PROF. JOSÉ DA SILVA", "EMEF Fulano", "Colégio Objetivo", "Escola Estadual X", "ETEC Fulano"
            var m = Regex.Match(text, @"(?m)\b((?:E\.\s?E\.|EE|E\.\s?M\.|EMEF|EMEI|EMEB|EEEFM|EEEM|EEFM|CIEP|CEU|ETEC|E\.\s?T\.\s?E\.\s?C\.|Escola Estadual|Escola Municipal|Escola Técnica|Escola Tecnica|ESCOLA ESTADUAL|ESCOLA MUNICIPAL|ESCOLA T[ÉE]CNICA|Col[ée]gio|COL[ÉE]GIO|Instituto Federal|INSTITUTO FEDERAL)(?![A-Za-zÀ-ÿ])[ .]*[^\n\r]{3,55})");
            if (m.Success) { var v = SchoolClean(m.Groups[1].Value); if (v != null) return v; }
            var known = First(all, Schools);
            if (known != null) return known;
            m = Regex.Match(text, @"(?m)\b((?:Universidade|UNIVERSIDADE|Faculdade|FACULDADE|Centro Universit[áa]rio|CENTRO UNIVERSIT[ÁA]RIO|Escola|ESCOLA|Instituto|INSTITUTO)[ ]+[^\n\r]{3,50})");
            if (m.Success) { var v = SchoolClean(m.Groups[1].Value); if (v != null) return v; }
            return null;
        }

        static string SchoolClean(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = Regex.Replace(s, @"(?i)\s*(cnpj|cie|c[oó]digo|inep|endere[cç]o|rua |av\.|avenida|telefone|tel\.|fone|cep|munic[ií]pio|cidade|diretoria|ato de cria|resolu[çc]|portaria|-\s*\d|\d{2}\.\d{3}|\(\d{2}\)).*$", "");
            s = Regex.Replace(s, @"\s+[-–|]\s+.*$", "");
            s = Regex.Replace(s, @"(?<=\s|^)[-–]+(?=\S)|(?<=\S)[-–]+(?=\s|$)", " ");   // "-Prof. Fulano-" → "Prof. Fulano"
            s = Regex.Replace(s, @"\s+", " ").Trim();
            s = Regex.Replace(s, @"(?i)\s*(,|;| certific| declar| atest| confer| torna p[úu]blico| no uso).*$", "");
            s = Regex.Replace(s, @"[\s,.;:\-–]+$", "").Trim();
            s = Regex.Replace(s, @"\s+", " ");
            if (s.Count(char.IsLetter) < 4) return null;
            var n = Classifier.Norm(s);
            if (Regex.IsMatch(n, @"^(escola|colegio|instituto|faculdade|universidade)( (de|do|da))?$")) return null;
            if (Regex.IsMatch(n, @"(certifica|declara|historico|conferimos|atestamos|aluno|nome)")) return null;
            if (s.Length > 50) { var cut = s.Substring(0, 50); var sp = cut.LastIndexOf(' '); s = sp > 15 ? cut.Substring(0, sp) : cut; }
            s = Classifier.TitleIfUpper(s);
            // siglas de escola ficam em maiúsculas
            s = Regex.Replace(s, @"^(?i:e\.\s?e\.)\s*", "E.E. ");
            s = Regex.Replace(s, @"^(?i:(emef|emei|emeb|eeefm|eeem|eefm|ciep|ceu|etec|ee))\b", x => x.Value.ToUpperInvariant());
            s = Regex.Replace(s, @"\b(?i:prof)\.?\s", "Prof. ");
            s = Regex.Replace(s, @"\b(?i:profa)\.?\s", "Profa. ");
            s = Regex.Replace(s, @"\b(?i:dr)\.?\s", "Dr. ");
            return s;
        }

        static readonly Regex CourseRe = new(
            @"(?im)(?:curso superior de tecnologia em|curso(?: livre| online| de capacita[çc][ãa]o| de qualifica[çc][ãa]o profissional| de aperfei[çc]oamento| t[ée]cnico)?(?: de| em|:)?|treinamento(?: de| em)?|workshop(?: de)?|forma[çc][ãa]o(?: em)?|m[óo]dulo|trilha|bootcamp|programa)\s+[""“']?([A-Za-zÀ-ÿ0-9&+#'./ ]{3,60}?)[""”']?\s*(?:[,.\n;]|$|,? com carga| com dura| realizado| ministrado| promovido| oferecido| no per[ií]odo| de \d| em \d| na modalidade| pela | pelo | carga)",
            RegexOptions.Compiled);

        static string CourseFromText(string text)
        {
            foreach (Match m in CourseRe.Matches(text ?? ""))
            {
                var c = m.Groups[1].Value.Trim();
                var n = Classifier.Norm(c);
                if (n.Length < 3 || Regex.IsMatch(n, @"^(de|do|da|em|com|e|o|a|no|na|que|realizado|concluido|carga horaria|livre|online)(\s|$)|carga horaria|^\d")) continue;
                if (c.Length > 50) { var cut = c.Substring(0, 50); var sp = cut.LastIndexOf(' '); c = sp > 15 ? cut.Substring(0, sp) : cut; }
                return c.Any(char.IsLower) ? char.ToUpper(c[0], PtBr) + c.Substring(1) : ToTitle(c.ToLower(PtBr));
            }
            return null;
        }

        // palavras de nome de arquivo que não dizem o assunto (scanner, img, digitalização, datas, números...)
        static readonly HashSet<string> GenericWords = new()
        {
            "scan","scanner","scaneado","escaneado","escanear","digitalizacao","digitalizacoes","digitalizado","digitalizada","img","image","imagem","imagens","foto","fotos","photo","pic","picture",
            "whatsapp","wa","screenshot","captura","tela","print","download","downloads","documento","documentos","doc","docs","arquivo","arquivos","file","pdf","jpg","jpeg","png","copia","copy",
            "final","novo","nova","new","versao","v","cam","camera","dcim","microsoft","lens","office","adobe","camscanner","genius","mobile","cs","de","do","da","dos","das","e","em","a","o","sem","titulo","untitled",
            "certificado","certificados","cert","diploma","atestado","declaracao","historico","comprovante","conta","fatura","boleto","recibo","nota","fiscal","contrato","pessoal","pessoais",
        };

        static bool GenericWord(string w) =>
            GenericWords.Contains(w) || Regex.IsMatch(w, @"^\d+$|^\(\d+\)$|^\d{1,4}[-.]\d{1,2}([-.]\d{1,4})?$|^(img|dsc|pxl|wa|vid|scan|doc)\d+|^\d+[a-z]{1,3}$|^[a-f0-9]{8,}$");

        /// <summary>
        /// O que o nome do arquivo já diz de útil ("Certificado - NoCode StartUp - Kevin - Bubble Avançado" → "Bubble Avançado"):
        /// tira palavras genéricas, a escola e o nome da pessoa.
        /// </summary>
        public static string FileSubject(string fileName, string text, string person, string school)
        {
            var stem = System.IO.Path.GetFileNameWithoutExtension(fileName ?? "");
            if (string.IsNullOrWhiteSpace(stem)) return null;
            stem = Regex.Replace(stem, @"\s*\(\d+\)$", "");
            var segs = Regex.Split(stem.Replace('_', ' '), @"\s+[-–|]\s+|\s*[–|]\s*|\s-|-\s");
            var personWords = new HashSet<string>(KnownFirstNames);
            void AddPerson(string n) { foreach (var w in Classifier.Norm(n ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)) if (w.Length >= 3) personWords.Add(w); }
            AddPerson(person);
            var cm = Regex.Match(text ?? "", @"(?i)(?:certificamos que|certifica que|conferido a|confere a|concedido a|outorga a|declaramos que)\s*:?\s*([A-Za-zÀ-ÿ' ]{5,60}?)\s*(?:,|\n|concluiu|participou|portador|inscrit|cpf|rg|realizou|com |obteve|frequentou)");
            if (cm.Success) AddPerson(cm.Groups[1].Value);
            var nschool = school == null ? null : Classifier.Norm(school).Replace(" ", "");
            var keep = new List<string>();
            foreach (var seg0 in segs)
            {
                var seg = Regex.Replace(seg0, @"\s+", " ").Trim(' ', '.', '-');
                // "Certificado de Bubble" → "Bubble"
                seg = Regex.Replace(seg, @"(?i)^certificados?\s+(de\s+conclus[ãa]o\s+)?(d[oae]s?\s+)?(curso\s+(de\s+)?)?", "").Trim();
                var n = Classifier.Norm(seg);
                var words = n.Split(new[] { ' ', '.', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
                // só palavras genéricas, números e datas: não diz nada
                if (words.All(GenericWord)) continue;
                if (words.Where(w => !GenericWord(w)).Sum(w => w.Count(char.IsLetter)) < 4) continue;
                if (nschool != null && n.Replace(" ", "") == nschool) continue;
                // nome de gente: a maioria das palavras é nome conhecido
                int pw = words.Count(w => personWords.Contains(w));
                if (pw > 0 && pw * 2 >= words.Count(w => w.Length > 2)) continue;
                if (Regex.IsMatch(n, @"^\d{6,}$|^[a-z]{0,3}\d{5,}")) continue;
                // tira as palavras genéricas da ponta ("Scanner Historico Fulano 2023" → "Fulano")
                var parts = Regex.Split(seg, @"\s+").ToList();
                while (parts.Count > 0 && GenericWord(Classifier.Norm(parts[0]).Trim('.', '(', ')'))) parts.RemoveAt(0);
                while (parts.Count > 0 && GenericWord(Classifier.Norm(parts[^1]).Trim('.', '(', ')'))) parts.RemoveAt(parts.Count - 1);
                seg = string.Join(" ", parts);
                if (seg.Count(char.IsLetter) < 4) continue;
                keep.Add(seg);
            }
            if (keep.Count == 0) return null;
            var r = string.Join(" – ", keep);
            if (r.Length > 60) { var cut = r.Substring(0, 60); var sp = cut.LastIndexOf(' '); r = sp > 20 ? cut.Substring(0, sp) : cut; }
            return Classifier.TitleIfUpper(r);
        }

        static readonly (string re, string name)[] Labs =
        {
            (@"fleury", "Fleury"), (@"delboni", "Delboni"), (@"lavoisier", "Lavoisier"), (@"hermes pardini", "Hermes Pardini"), (@"sabin", "Sabin"), (@"(^|\W)dasa(\W|$)", "Dasa"),
            (@"albert einstein", "Einstein"), (@"sirio[- ]libanes", "Sírio-Libanês"), (@"cura (medicina|diagnostic)", "CURA"), (@"a\+ medicina", "a+ Medicina"), (@"labi exames", "Labi"),
            (@"dr\.? ?consulta", "Dr. Consulta"), (@"(^|\W)ubs(\W|$)|unidade basica de saude", "UBS"), (@"(^|\W)upa(\W|$)", "UPA"), (@"oswaldo cruz", "Oswaldo Cruz"),
        };

        static string HealthPlace(string text)
        {
            var known = First(Classifier.Norm(text ?? ""), Labs);
            if (known != null) return known;
            var m = Regex.Match(text ?? "", @"\b((?:Hospital|Cl[íi]nica|Laborat[óo]rio|Policl[íi]nica|Centro M[ée]dico)[ ]+(?:de |do |da |dos |das )?[A-ZÀ-Ý][A-Za-zÀ-ÿ]+(?:[ ]+(?:de |do |da |e )?[A-ZÀ-Ý][A-Za-zÀ-ÿ]+){0,2})");
            if (m.Success && m.Groups[1].Value.Length <= 40) return Classifier.TitleIfUpper(m.Groups[1].Value.Trim());
            m = Regex.Match(text ?? "", @"(?i)\b(HOSPITAL|CL[ÍI]NICA|LABORAT[ÓO]RIO)[ ]+([A-ZÀ-Ý ]{3,30})");
            if (m.Success) return Classifier.TitleIfUpper((m.Groups[1].Value + " " + m.Groups[2].Value).Trim());
            m = Regex.Match(text ?? "", @"\b(Dra?\.?)[ ]+([A-ZÀ-Ý][a-zà-ÿ]+(?:[ ]+[A-ZÀ-Ý][a-zà-ÿ]+)?)");
            if (m.Success) return (m.Groups[1].Value.TrimEnd('.') + ". " + m.Groups[2].Value).Trim();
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
