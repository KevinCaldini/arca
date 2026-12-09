using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Arca
{
    /// <summary>Reconhece o tipo do documento, de quem ele é, o vencimento e um detalhe útil (endereço, placa).</summary>
    public static class Classifier
    {
        public sealed class Result
        {
            public string Kind;
            public int Score;
            public string PersonName;   // nome completo achado no texto
            public bool StrongName;     // veio de Nome/Titular/Pagador (pode criar pessoa nova)
            public DateTime? Expiry;
            public string ExpiryKind;
            public string Info;
            public string Category;
            /// <summary>Nome pelo conteúdo, sem extensão (null = mantém o do arquivo).</summary>
            public string Title;
        }

        sealed class Rule { public string Kind; public (Regex re, int w)[] Text; public (Regex re, int w)[] File; }

        static Regex R(string p) => new(p, RegexOptions.Compiled | RegexOptions.CultureInvariant);

        static Rule Mk(string kind, string[] text, string[] file)
        {
            (Regex, int) P(string s) { var i = s.LastIndexOf('|'); return (R(s.Substring(0, i)), int.Parse(s.Substring(i + 1))); }
            return new Rule { Kind = kind, Text = text.Select(P).ToArray(), File = file.Select(P).ToArray() };
        }

        // padrão: "regex|peso" (o último | separa o peso)
        static readonly Rule[] Rules =
        {
            Mk("rg", new[] { @"registro geral|5", @"carteira de identidade|5", @"seguranca publica|2", @"instituto de identificacao|3", @"identidade nacional|4" },
                     new[] { @"(^|[^a-z])rg([^a-z]|$)|5", @"identidade|5", @"(^|[^a-z])cin([^a-z]|$)|3" }),
            Mk("cnh", new[] { @"carteira nacional de habilitacao|6", @"permissao para dirigir|4", @"renach|4", @"cat\.? ?hab|3", @"detran|1" },
                     new[] { @"(^|[^a-z])cnh([^a-z]|$)|6", @"habilitacao|5" }),
            Mk("cpf", new[] { @"cadastro de pessoas? fisicas?|5", @"situacao cadastral|3" },
                     new[] { @"(^|[^a-z])cpf([^a-z]|$)|5" }),
            Mk("passaporte", new[] { @"passaporte|5", @"passport|4" }, new[] { @"passaporte|6", @"passport|6" }),
            Mk("certidao", new[] { @"certidao de (nascimento|casamento|obito)|6", @"registro civil das pessoas naturais|4" },
                     new[] { @"certidao|6", @"nascimento|3", @"casamento|3" }),
            Mk("titulo", new[] { @"titulo de eleitor|5", @"justica eleitoral|3", @"zona eleitoral|2" }, new[] { @"titulo (de )?eleit(or|oral)|6", @"e-?titulo|6", @"(^|[^a-z])titulo([^a-z]|$)|4" }),
            Mk("reservista", new[] { @"certificado de reservista|6", @"certificado de dispensa de incorporacao|6", @"dispensa de incorporacao|5", @"certificado de alistamento militar|6", @"servico militar|3", @"ministerio da defesa|2", @"(^|\W)exercito brasileiro|2", @"junta de servico militar|4", @"(^|\W)ra(\W).{0,10}\d{6,}|1" },
                     new[] { @"reservista|7", @"alistamento|6", @"dispensa militar|6", @"(^|[^a-z])cdi([^a-z]|$)|5" }),
            Mk("sus", new[] { @"cartao nacional de saude|6", @"cartao (do )?sus|6", @"(^|\W)cns(\W|$)|3", @"sistema unico de saude|3" },
                     new[] { @"cartao (do )?sus|7", @"(^|[^a-z])sus([^a-z]|$)|5", @"(^|[^a-z])cns([^a-z]|$)|5" }),
            Mk("pis", new[] { @"(^|\W)pis/pasep|5", @"numero de identificacao social|5", @"(^|\W)nis(\W|$)|2", @"cartao cidadao|4", @"inscricao no pis|5" },
                     new[] { @"(^|[^a-z])pis([^a-z]|$)|6", @"(^|[^a-z])nis([^a-z]|$)|6", @"pasep|6" }),
            Mk("conselho", new[] { @"ordem dos advogados|5", @"conselho regional de (medicina|engenharia|enfermagem|contabilidade|odontologia|psicologia|farmacia|administracao|nutricao|fisioterapia|educacao fisica|arquitetura|corretores)|5", @"carteira de identidade profissional|6", @"cedula de identidade profissional|6" },
                     new[] { @"(^|[^a-z])(oab|crea|coren|crc|cro|crp|crf|cra|crn|crefito|cref|cau|creci)([^a-z]|$)|6", @"carteira profissional|6" }),
            Mk("estrangeiro", new[] { @"registro nacional migratorio|6", @"carteira de registro nacional migratorio|6", @"registro nacional de estrangeiro|6", @"(^|\W)crnm(\W|$)|5", @"(^|\W)rne(\W|$)|3" },
                     new[] { @"(^|[^a-z])(rnm|rne|crnm)([^a-z]|$)|6" }),
            Mk("estudante", new[] { @"carteira de (identificacao )?estudant|6", @"documento do estudante|6", @"carteira estudantil|6", @"(^|\W)une(\W|$).{0,40}ubes|4" },
                     new[] { @"carteir(a|inha) de estudante|7", @"carteira estudantil|7" }),
            Mk("docpessoal", new[] { @"documento de identificacao|3", @"carteira de identidade|2", @"documento oficial|2", @"identificacao civil|3", @"carteira funcional|5", @"carteira de identidade militar|5", @"identidade funcional|5" },
                     new[] { @"(^|[^a-z])documentos? (pessoa(l|is)|de identificacao)|6", @"(^|[^a-z])(meus )?documentos? (do|da|de) [a-z]+|4", @"carteira funcional|6", @"carteirinha|5" }),
            Mk("diploma", new[] { @"(^|\W)diploma(\W|$)|5", @"historico\s*escolar|7", @"historico (do aluno|academico)|6", @"conferido o grau|4", @"colacao de grau|4", @"ensino (medio|fundamental)|2", @"bacharel|2", @"graduacao em|2",
                                  @"certificado de conclusao do ensino (medio|fundamental)|7", @"componentes? curricular|3", @"(^|\W)disciplinas?(\W|$)|1", @"(^|\W)serie(\W|$)|1" },
                     new[] { @"diploma|6", @"historico|6" }),
            Mk("escolar", new[] { @"declaracao de (matricula|escolaridade|frequencia|conclusao|transferencia)|7", @"atestado de (matricula|frequencia|escolaridade)|7", @"boletim (escolar|de notas)?|5", @"comprovante de matricula|7",
                                  @"requerimento de matricula|5", @"ficha de matricula|6", @"rematricula|4", @"(^|\W)(aluno|aluna|estudante)(\W|$)|1", @"ano letivo|2", @"(^|\W)(ra|r\.a\.)\s*[:\-]?\s*\d{4,}|2" },
                     new[] { @"boletim|7", @"declaracao (de )?(matricula|escolar|escolaridade)|7", @"matricula escolar|7", @"comprovante de matricula|7" }),
            Mk("curso", new[] { @"certificamos que|6", @"certifica(-se)? que|4", @"carga horaria|4", @"concluiu (o|com exito|com aproveitamento)|3", @"participou (do|da)|3", @"(^|\W)curso(\W|$)|2", @"workshop|2", @"treinamento|2", @"(\d+) ?(h|horas)(\W|$)|1", @"certificado de conclusao|3", @"certificado de participacao|5", @"(^|\W)certificado(\W|$)|3" },
                     new[] { @"certificado|5", @"(^|[^a-z])curso([^a-z]|$)|4", @"certificate|5" }),
            Mk("comprovante", new[] { @"comprovante de (residencia|endereco)|6", @"conta de (energia|luz|agua|gas)|4", @"energia eletrica|3", @"kwh|2",
                                      @"unidade consumidora|3", @"(fatura|conta) de agua|4", @"saneamento|2",
                                      @"(sabesp|cedae|copasa|sanepar|embasa|compesa|caesb|corsan|casan)|3",
                                      @"(enel|cpfl|cemig|copel|neoenergia|coelba|celesc|equatorial|energisa|elektro|light s\.?a)|3", @"(comgas|naturgy)|3", @"conta (de )?(internet|telefone|celular)|5", @"internet fibra|banda larga|(^|\W)fibra(\W|$)|3", @"(^|\W)(vivo|claro|tim)(\W|$)|2", @"(^|\W)fatura(\W|$)|1" },
                     new[] { @"comprovante (de )?(residencia|endereco)|7", @"conta (de )?(luz|agua|energia|gas)|6", @"(enel|sabesp|cpfl|cemig|copel|light)|5" }),
            Mk("iptu", new[] { @"iptu|5", @"imposto predial|5" }, new[] { @"iptu|7" }),
            Mk("condominio", new[] { @"condominio|3", @"taxa condominial|4" }, new[] { @"condominio|6" }),
            Mk("escritura", new[] { @"escritura publica|6", @"escritura de (compra e venda|doacao|inventario)|6", @"tabeliao|3", @"tabeliona|3", @"registro de imoveis|4",
                                    @"outorgante|3", @"outorgad[oa]|3", @"lavrad[ao]|2", @"matricula (n|no|numero)|2" },
                     new[] { @"escritura|7", @"matricula|4" }),
            Mk("contrato", new[] { @"contrato|2", @"contratante|3", @"contratad[ao]|2", @"clausula|2", @"locador|3", @"locatari[oa]|3", @"pelo presente instrumento|4", @"testemunhas|1" },
                     new[] { @"contrato|6" }),
            Mk("boleto", new[] { @"\d{5}\.\d{5} ?\d{5}\.\d{6} ?\d{5}\.\d{6} ?\d ?\d{14}|6", @"linha digitavel|3", @"beneficiario|2", @"pagador|2", @"sacado|2",
                                 @"nosso numero|3", @"ficha de compensacao|3", @"local de pagamento|2", @"boleto|2" },
                     new[] { @"boleto|7", @"fatura|3", @"(^|[^a-z])2a via|3" }),
            Mk("ipva", new[] { @"ipva|5", @"licenciamento anual|3", @"(^|\W)dpvat|2" }, new[] { @"ipva|7", @"licenciamento|6" }),
            Mk("crlv", new[] { @"certificado de registro e licenciamento|6", @"(^|\W)crlv|5", @"(^|\W)crv(\W|$)|3", @"renavam|2", @"chassi|2" },
                     new[] { @"crlv|7", @"(^|[^a-z])crv([^a-z]|$)|6", @"documento do (carro|veiculo|moto)|6" }),
            Mk("multa", new[] { @"auto de infracao|6", @"notificacao de (autuacao|penalidade)|7", @"infracao de transito|6", @"multa de transito|6", @"(^|\W)ait(\W|$)|2", @"codigo da infracao|4", @"orgao autuador|5" },
                     new[] { @"multa|7", @"infracao|6", @"autuacao|6" }),
            Mk("pagamento", new[] { @"comprovante de (pagamento|transferencia|pix|deposito)|7", @"transferencia (pix|realizada|efetuada)|5", @"(^|\W)pix(\W|$)|2", @"id da transacao|id/transacao|e2e|4", @"autenticacao (mecanica|bancaria)|3", @"pagamento (efetuado|realizado)|4", @"recibo de pagamento|5" },
                     new[] { @"comprovante (de )?(pagamento|pix|transferencia)|7", @"(^|[^a-z])pix([^a-z]|$)|6", @"recibo|5" }),
            Mk("extrato", new[] { @"extrato (de conta|bancario|mensal|consolidado|da conta)|6", @"saldo anterior|4", @"saldo (disponivel|final|do dia)|3", @"lancamentos|2", @"(^|\W)extrato(\W|$)|3" },
                     new[] { @"extrato|7" }),
            Mk("notafiscal", new[] { @"danfe|5", @"nota fiscal|4", @"(^|\W)nfc?-?e(\W|$)|3", @"chave de acesso|3", @"documento auxiliar da nota|5" },
                     new[] { @"nota fiscal|7", @"danfe|7", @"(^|[^a-z])nfc?-?e([^a-z]|$)|6", @"(^|[^a-z])nf[ _-]|5" }),
            Mk("garantia", new[] { @"certificado de garantia|6", @"termo de garantia|6", @"garantia estendida|5", @"prazo de garantia|3" }, new[] { @"garantia|7" }),
            Mk("apolice", new[] { @"apolice|5", @"seguradora|3", @"segurado|2", @"vigencia|2", @"sinistro|1" }, new[] { @"apolice|7", @"seguro|6" }),
            Mk("saude", new[] { @"laudo|3", @"resultado de exame|4", @"(^|\W)exames?(\W|$)|2", @"receituario|4", @"receita medica|4", @"prescricao|3", @"(^|\W)crm(\W|$)|2",
                                @"paciente|2", @"carteira de vacinacao|5", @"vacina|3", @"plano de saude|3", @"(unimed|amil|hapvida|notredame|sulamerica saude|bradesco saude)|3", @"atestado|3",
                                @"solicitacao de exames?|4", @"pedido de exames?|4", @"guia sp/?sadt|5", @"atestado de saude ocupacional|6", @"exame (admissional|demissional|periodico)|5" },
                     new[] { @"exame|6", @"laudo|6", @"receita|5", @"vacina|6", @"atestado|6", @"unimed|5", @"plano de saude|6" }),
            Mk("trabalho", new[] { @"holerite|5", @"contracheque|5", @"demonstrativo de pagamento|5", @"carteira de trabalho|5", @"(^|\W)ctps(\W|$)|5", @"(^|\W)fgts|3", @"termo de rescisao|5", @"aviso de ferias|6", @"recibo de ferias|6", @"seguro[- ]desemprego|7", @"aviso previo|5", @"declaracao de vinculo|6" },
                     new[] { @"holerite|7", @"contracheque|7", @"ctps|7", @"fgts|6", @"rescisao|6", @"ferias|6", @"seguro[ -]?desemprego|7" }),
            Mk("imposto", new[] { @"declaracao de ajuste anual|6", @"imposto (sobre a|de) renda|4", @"recibo de entrega|2", @"receita federal|2", @"(^|\W)darf(\W|$)|4" },
                     new[] { @"irpf|7", @"imposto de renda|7", @"darf|6", @"declaracao ir|6" }),
        };

        /// <summary>Conserta trocas comuns do reconhecimento de texto em palavras: "hist0rico" → "historico", "escoIar" já vira minúscula.</summary>
        public static string OcrFix(string nt)
        {
            if (string.IsNullOrEmpty(nt)) return nt;
            nt = Regex.Replace(nt, @"(?<=[a-z])0(?=[a-z])|(?<=[a-z]{2})0(?![0-9])|(?<![0-9])0(?=[a-z]{2})", "o");
            nt = Regex.Replace(nt, @"(?<=[a-z])1(?=[a-z])", "l");
            nt = Regex.Replace(nt, @"(?<=[a-z])5(?=[a-z])", "s");
            nt = Regex.Replace(nt, @"(?<=[a-z])\|(?=[a-z])", "l");
            return nt;
        }

        public static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var c in d)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c == 'º' || c == '°' ? 'o' : c);
            }
            return Regex.Replace(sb.ToString(), @"[ \t\r\f\v]+", " ");
        }

        /// <summary>O documento é de um tipo que vale guardar? (Pontuação mínima atingida.)</summary>
        public static Result Classify(string fileName, string text, string fullPath, int minScore = 5)
        {
            var nf = Norm(System.IO.Path.GetFileNameWithoutExtension(fileName)).Replace('_', ' ');
            var nt = OcrFix(Norm(text ?? ""));
            if (nt.Length > 12000) nt = nt.Substring(0, 12000);

            var scores = new Dictionary<string, int>();
            foreach (var r in Rules)
            {
                int s = 0;
                foreach (var (re, w) in r.Text) if (re.IsMatch(nt)) s += w;
                foreach (var (re, w) in r.File) if (re.IsMatch(nf)) { s += w; break; }
                if (s > 0) scores[r.Kind] = s;
            }
            if (scores.Count == 0) return null;

            int Sc(string k) => scores.TryGetValue(k, out var v) ? v : 0;
            var best = scores.OrderByDescending(kv => kv.Value).First();
            string kind = best.Key;
            // tipos específicos ganham do genérico quando aparecem com força
            if (kind == "boleto" && Sc("pagamento") >= 7) kind = "pagamento";
            if (kind == "boleto" || kind == "comprovante")
            {
                if (Sc("iptu") >= 5) kind = "iptu";
                else if (Sc("ipva") >= 5) kind = "ipva";
                else if (Sc("condominio") >= 4) kind = "condominio";
                else if (Sc("comprovante") >= 5) kind = "comprovante";
            }
            if (kind == "contrato" && Sc("escritura") >= 6) kind = "escritura";
            if (kind == "contrato" && Sc("apolice") >= 5) kind = "apolice";
            if (kind == "rg" && Sc("cnh") >= 6) kind = "cnh";
            if (kind == "curso" && Sc("reservista") >= 6) kind = "reservista";
            bool historico = Regex.IsMatch(nt, @"historico\s*escolar|historico (do aluno|academico)") || Regex.IsMatch(nf, @"historico");
            if (kind == "curso" && historico) kind = "diploma";
            if (kind == "apolice" && Regex.IsMatch(nt + " " + nf, @"seguro[- ]?desemprego")) kind = "trabalho";
            if (kind == "diploma" && !historico && Sc("curso") >= Sc("diploma") - 1 && Sc("curso") >= 8) kind = "curso";
            if (kind == "escolar" && historico) kind = "diploma";
            if (kind == "curso" && Regex.IsMatch(nt, @"conclusao do ensino (medio|fundamental)|conclu(iu|sao de) o ensino (medio|fundamental)")) kind = "diploma";
            if (kind == "notafiscal" && Sc("garantia") >= 6) kind = "garantia";
            int score = Sc(kind);
            if (score < minScore) return null;

            var res = new Result { Kind = kind, Score = score, Category = Catalog.Kind(kind).Category };
            res.Category = RefineCategory(kind, nt + " " + nf, res.Category);
            FindExpiry(kind, nt, res);
            res.Info = FindInfo(kind, text ?? "");
            res.PersonName = FindName(text ?? "", kind, out var strong);
            res.StrongName = strong;
            res.Title = Namer.Build(kind, text ?? "", fileName, res.PersonName);
            return res;
        }

        // assunto do documento: decide a pasta de contratos, seguros, boletos, notas e garantias
        static readonly (string cat, (Regex re, int w)[] rules)[] Subjects =
        {
            (Catalog.Carro, new[] { (R(@"chassi"), 3), (R(@"renavam"), 3), (R(@"motocicleta|(^|\W)motos?(\W|$)|motoneta|scooter"), 3), (R(@"automovel|automoveis"), 3),
                (R(@"veiculos?(\W|$)"), 2), (R(@"(^|\W)carros?(\W|$)"), 2), (R(@"condutor"), 2), (R(@"(^|\W)fipe(\W|$)"), 2), (R(@"seguro auto|auto ?seguro"), 3),
                (R(@"cilindrada|ano/modelo|ano modelo|marca/modelo"), 2), (R(@"(^|\W)placa(\W|$)"), 2), (R(@"honda|yamaha|suzuki|kawasaki|harley|chevrolet|volkswagen|fiat|toyota|hyundai|renault|jeep"), 1),
                (R(@"licenciamento|detran|ipva"), 2) }),
            (Catalog.Casa, new[] { (R(@"seguro residencial|residencial (compreensivo|plus)|apolice residencial"), 4), (R(@"imovel|imoveis"), 2), (R(@"aluguel|locacao|locador|locatari"), 3),
                (R(@"condominio"), 2), (R(@"financiamento imobiliario|credito imobiliario"), 4), (R(@"iptu"), 3), (R(@"matricula do imovel|registro de imoveis"), 3) }),
            (Catalog.Saude, new[] { (R(@"plano de saude|seguro saude|odontolog"), 3), (R(@"unimed|amil|hapvida|notredame|sulamerica saude|bradesco saude|porto saude"), 3),
                (R(@"hospital|clinica|laboratorio"), 1), (R(@"medic[oa]|paciente"), 1) }),
            (Catalog.Trabalho, new[] { (R(@"contrato de trabalho|contrato de experiencia|(^|\W)clt(\W|$)|ctps"), 3), (R(@"empregador|empregad[oa]|salario"), 2) }),
            (Catalog.Educacao, new[] { (R(@"escola|colegio|faculdade|universidade"), 2), (R(@"mensalidade|matricula escolar|ano letivo|semestre letivo"), 3), (R(@"(^|\W)curso(\W|$)"), 1) }),
            (Catalog.Viagens, new[] { (R(@"passagem aerea|cartao de embarque|bilhete aereo|localizador"), 3), (R(@"(^|\W)voo(\W|$)|hotel|hospedagem|reserva"), 2), (R(@"seguro viagem"), 4) }),
        };

        static string RefineCategory(string kind, string t, string cat)
        {
            if (!(kind is "contrato" or "apolice" or "boleto" or "garantia" or "notafiscal")) return cat;
            string best = null; int bestScore = 0;
            foreach (var (c, rules) in Subjects)
            {
                int sc = 0;
                foreach (var (re, w) in rules) if (re.IsMatch(t)) sc += w;
                if (sc > bestScore) { bestScore = sc; best = c; }
            }
            // nota fiscal e garantia só mudam de pasta com assunto bem claro (moto, carro...)
            int need = kind is "notafiscal" or "garantia" ? 5 : 3;
            return bestScore >= need ? best : cat;
        }

        static readonly Regex DateRe = R(@"(\d{2})[/.\-](\d{2})[/.\-](\d{4})");

        static DateTime? ParseDate(Match m)
        {
            if (!int.TryParse(m.Groups[1].Value, out var d) || !int.TryParse(m.Groups[2].Value, out var mo) || !int.TryParse(m.Groups[3].Value, out var y)) return null;
            if (y < 1990 || y > 2100 || mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) return null;
            return new DateTime(y, mo, d);
        }

        /// <summary>Datas que aparecem logo depois de uma palavra-chave.</summary>
        static List<DateTime> DatesAfter(string t, string keyword, int window = 70)
        {
            var list = new List<DateTime>();
            foreach (Match k in Regex.Matches(t, keyword))
            {
                var seg = t.Substring(k.Index, Math.Min(window, t.Length - k.Index));
                foreach (Match m in DateRe.Matches(seg)) { var dt = ParseDate(m); if (dt != null) list.Add(dt.Value); }
            }
            return list;
        }

        static void FindExpiry(string kind, string t, Result r)
        {
            List<DateTime> ds;
            switch (kind)
            {
                case "cnh": case "rg": case "passaporte": case "estrangeiro": case "estudante":
                    ds = DatesAfter(t, @"validade|valido ate|date of expiry|expiracao");
                    if (ds.Count > 0) { r.Expiry = ds.Max(); r.ExpiryKind = "vence"; }
                    break;
                case "boleto": case "iptu": case "condominio": case "ipva": case "comprovante":
                    ds = DatesAfter(t, @"vencimento|(^|\W)venc\.?(\W)|pagavel ate|data limite", 50);
                    if (ds.Count > 0) { r.Expiry = ds.First(); r.ExpiryKind = "vence"; }
                    break;
                case "apolice": case "contrato":
                    ds = DatesAfter(t, @"vigencia|termino|valido ate|fim d[ao]", 90);
                    if (ds.Count > 0) { r.Expiry = ds.Max(); r.ExpiryKind = "vence"; }
                    break;
                case "garantia":
                    ds = DatesAfter(t, @"garantia ate|valida ate|validade|termino", 60);
                    if (ds.Count > 0) { r.Expiry = ds.Max(); r.ExpiryKind = "garantia"; }
                    break;
                case "notafiscal":
                    ds = DatesAfter(t, @"emissao|data de emissao|dt\. ?emissao", 50);
                    if (ds.Count > 0) { r.Expiry = ds.First().AddYears(1); r.ExpiryKind = "garantia"; }
                    break;
            }
        }

        static readonly Regex AddressRe = new(@"(?i)\b((?:rua|r\.|avenida|av\.|alameda|al\.|travessa|tv\.|estrada|rodovia|praça|praca)\s+[A-Za-zÀ-ÿ0-9'. ]{3,45}?)\s*,?\s*(?:n[º°o.]*\s*)?(\d{1,5})\b", RegexOptions.Compiled);
        static readonly Regex PlateRe = new(@"\b([A-Z]{3})-?(\d[A-Z0-9]\d{2})\b", RegexOptions.Compiled);

        static string FindInfo(string kind, string text)
        {
            if (kind is "escritura" or "comprovante" or "iptu" or "condominio" or "contrato" or "apolice")
            {
                var m = AddressRe.Match(text);
                if (m.Success)
                {
                    var street = Regex.Replace(m.Groups[1].Value, @"\s+", " ").Trim();
                    street = TitleIfUpper(street);
                    return "endereço: " + street + ", " + m.Groups[2].Value;
                }
            }
            if (kind is "crlv" or "ipva")
            {
                var m = PlateRe.Match(text);
                if (m.Success) return "placa " + m.Groups[1].Value + m.Groups[2].Value;
            }
            return null;
        }

        // ---------------- nomes de pessoas ----------------

        static readonly Regex NameLabelRe = new(
            @"(?im)(?:^|[\s:])(nome do alun[oa]|nome do estudante|nome(?: civil| do titular| completo| do segurado| do paciente)?|titular|pagador|sacado|cliente|destinat[aá]rio|contratante|locat[aá]ri[oa]|outorgante|segurad[oa]|propriet[aá]ri[oa]|paciente|declarante|funcion[aá]ri[oa]|empregad[oa]|portador|comprador|adquirente|alun[oa]\(a\)|alun[oa]|estudante|certificamos que|certifica que|declaramos que|atestamos que)(?![A-Za-zÀ-ÿ])\s*[:\-–]?\s*(?:\r?\n\s*)?([A-Za-zÀ-ÿ'´ ]{5,70})",
            RegexOptions.Compiled);

        static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
        {
            "cpf","rg","cnpj","data","endereco","rua","avenida","documento","nascimento","numero","valor","cidade","estado","uf","cep","sexo","nacionalidade",
            "filiacao","assinatura","local","emissao","validade","categoria","registro","identidade","telefone","email","bairro","municipio","codigo","pagamento",
            "vencimento","nosso","agencia","conta","referencia","total","pai","mae","doc","orgao","emissor","observacoes","naturalidade","profissao","estado civil"
        };

        static readonly Regex Company = R(@"(^|\s)(ltda|s/?a|eireli|me|epp|banco|prefeitura|municipio|energia|saneamento|companhia|cia|servicos|comercio|seguros?|seguradora|distribuidora|condominio|governo|secretaria|departamento|detran|receita|federal|ministerio|hospital|clinica|laboratorio|unimed|associacao|instituto|tabeliao|cartorio|fundacao|universidade|escola|colegio|telecom|telefonica|claro|vivo|oi|tim|net|internet|loja|magazine|ponto|americanas|mercado|caixa|itau|bradesco|santander|nubank|inter|sicredi|sicoob)(\s|$)");

        static readonly HashSet<string> Particles = new() { "da", "de", "do", "das", "dos", "e" };

        static readonly HashSet<string> StrongLabels = new()
        {
            "nome", "nome civil", "nome do titular", "nome completo", "nome do segurado", "nome do paciente",
            "titular", "pagador", "sacado", "paciente", "segurado", "segurada", "destinatario", "declarante",
            "nome do aluno", "nome do aluna", "aluno", "aluna", "aluno(a)", "nome do estudante", "certificamos que", "certifica que"
        };

        static readonly HashSet<string> NotName = new()
        {
            "o","a","os","as","ou","um","uma","uns","umas","para","pela","pelo","com","sem","que","no","na","nos","nas","em","por","ao","aos",
            "sr","sra","senhor","senhora","dr","dra","este","esta","esse","essa","seu","sua","meu","minha","todos","todas","nao","sim"
        };

        /// <summary>Pessoa criada por engano em versões antigas ("O", "Ou"...).</summary>
        public static bool IsBadPersonName(string name)
        {
            var n = Norm(name ?? "").Trim();
            return n.Length < 3 || NotName.Contains(n.Split(' ')[0]);
        }

        /// <summary>Nome da pessoa e se veio de um campo forte (Nome, Titular, Pagador...).</summary>
        public static string FindName(string text, string kind) => FindName(text, kind, out _);

        public static string FindName(string text, string kind, out bool strong)
        {
            strong = false;
            foreach (Match m in NameLabelRe.Matches(text))
            {
                var label = Norm(m.Groups[1].Value);
                if (kind == "boleto" && label != "pagador" && label != "sacado" && label != "nome" && label != "cliente") continue;
                var raw = m.Groups[2].Value;
                var words = new List<string>();
                bool bad = false;
                foreach (var w0 in Regex.Split(raw.Trim(), @"\s+"))
                {
                    var w = w0.Trim('\'', '´');
                    var nw = Norm(w);
                    if (nw.Length == 0) continue;
                    if (Stop.Contains(nw)) break;
                    bool particle = Particles.Contains(nw);
                    // nome de gente: cada palavra começa com maiúscula (menos "da", "de", "dos"...)
                    if (!particle && !char.IsUpper(w[0])) { if (words.Count >= 2) break; bad = true; break; }
                    if (!particle && NotName.Contains(nw)) { bad = true; break; }
                    words.Add(w);
                    if (words.Count >= 7) break;
                }
                if (bad) continue;
                while (words.Count > 0 && Particles.Contains(Norm(words[^1]))) words.RemoveAt(words.Count - 1);
                var real = words.Where(w => !Particles.Contains(Norm(w))).ToList();
                if (real.Count < 2 || real.Any(w => w.Length < 2) || real[0].Length < 3 || real[^1].Length < 3) continue;
                var name = string.Join(" ", words);
                if (Company.IsMatch(Norm(name))) continue;
                if (name.Length > 60) continue;
                strong = StrongLabels.Contains(label);
                return TitleIfUpper(name);
            }
            return null;
        }

        /// <summary>Quem do cofre aparece escrito no texto: primeiro e último nome perto um do outro (ou só o primeiro, se for único).</summary>
        public static string FindMention(string text, List<(string id, string first, string last)> idx)
        {
            if (string.IsNullOrEmpty(text) || idx.Count == 0) return null;
            var nt = Classifier.Norm(text);
            if (nt.Length > 20000) nt = nt.Substring(0, 20000);
            var hits = new Dictionary<string, int>();
            foreach (var (id, first, last) in idx)
            {
                foreach (Match m in Regex.Matches(nt, @"(?<![a-z])" + Regex.Escape(first) + @"(?![a-z])"))
                {
                    int score = 1;
                    if (last != null)
                    {
                        var win = nt.Substring(m.Index, Math.Min(70, nt.Length - m.Index));
                        if (Regex.IsMatch(win, @"(?<![a-z])" + Regex.Escape(last) + @"(?![a-z])")) score = 3; else continue;
                    }
                    else if (idx.Count(x => x.first == first && x.id != id) > 0) continue;   // primeiro nome repetido entre pessoas
                    hits[id] = Math.Max(hits.TryGetValue(id, out var v) ? v : 0, score);
                }
            }
            if (hits.Count == 0) return null;
            // o nome da conta do Windows costuma ser a mesma pessoa já cadastrada
            if (hits.Count > 1 && hits.ContainsKey("me")) hits.Remove("me");
            var best = hits.OrderByDescending(h => h.Value).First();
            // dois nomes completos diferentes no mesmo documento: não chuta
            if (hits.Count(h => h.Value == best.Value) > 1) return null;
            return best.Key;
        }

        public static string TitleIfUpper(string s)
        {
            if (s.Any(char.IsLower)) return s;
            var ti = new CultureInfo("pt-BR").TextInfo;
            var parts = s.ToLower(new CultureInfo("pt-BR")).Split(' ');
            for (int i = 0; i < parts.Length; i++)
                if (!(i > 0 && Particles.Contains(Norm(parts[i])))) parts[i] = ti.ToTitleCase(parts[i]);
            return string.Join(" ", parts);
        }

        /// <summary>Chave para comparar nomes: primeiro e último nome, sem acento.</summary>
        public static string NameKey(string full)
        {
            var p = Norm(full).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !Particles.Contains(w)).ToList();
            if (p.Count == 0) return "";
            return p.Count == 1 ? p[0] : p[0] + " " + p[^1];
        }

        static readonly Dictionary<string, string> Relations = new()
        {
            ["pai"] = "Pai", ["papai"] = "Pai", ["mae"] = "Mãe", ["mamae"] = "Mãe", ["esposa"] = "Esposa", ["marido"] = "Marido",
            ["filho"] = "Filho", ["filha"] = "Filha", ["avo"] = "Avó", ["vovo"] = "Vovó", ["vo"] = "Vó", ["irmao"] = "Irmão", ["irma"] = "Irmã",
            ["sogro"] = "Sogro", ["sogra"] = "Sogra", ["namorada"] = "Namorada", ["namorado"] = "Namorado", ["tio"] = "Tio", ["tia"] = "Tia",
        };

        /// <summary>Parentesco escrito no caminho ou no nome do arquivo ("Documentos\Pai\...", "cnh-mae.pdf").</summary>
        public static string RelationFromPath(string path, string root)
        {
            var rel = path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length) : path;
            foreach (var seg in Regex.Split(Norm(rel), @"[\\/ _\-.()]+"))
                if (Relations.TryGetValue(seg, out var name)) return name;
            return null;
        }
    }
}
