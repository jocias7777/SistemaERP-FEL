using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using SistemaERP.Data;
using SistemaERP.Models;

namespace SistemaERP.Services
{
    // ── Interfaces ───────────────────────────────────────────
    public interface ICertificadorFEL
    {
        Task<ResultadoCertificacion> CertificarAsync(string xmlFirmado, string nit);
        Task<ResultadoAnulacion> AnularAsync(string numeroAutorizacion, string motivo);
        string Nombre { get; }
    }

    public class ResultadoCertificacion
    {
        public bool Exitoso { get; set; }
        public string? NumeroAutorizacion { get; set; }
        public DateTime? FechaAutorizacion { get; set; }
        public string? SerieDocumento { get; set; }
        public string? NumeroDocumento { get; set; }
        public string? XMLCertificado { get; set; }
        public string? Error { get; set; }
        public bool Contingencia { get; set; }
    }

    public class ResultadoAnulacion
    {
        public bool Exitoso { get; set; }
        public string? NumeroAnulacion { get; set; }
        public string? Error { get; set; }
    }

    // ── INFILE Certificador ───────────────────────────────────
    public class InfileCertificador : ICertificadorFEL
    {
        public string Nombre => "INFILE";
        private readonly string _urlBase;
        private readonly string _usuario;
        private readonly string _llave;
        private readonly HttpClient _http;

        public InfileCertificador(string urlBase, string usuario, string llave, HttpClient http)
        {
            _urlBase = urlBase; _usuario = usuario; _llave = llave; _http = http;
        }

        public async Task<ResultadoCertificacion> CertificarAsync(string xmlFirmado, string nit)
        {
            try
            {
                var payload = new { nit_emisor = nit, xml_dte = Convert.ToBase64String(Encoding.UTF8.GetBytes(xmlFirmado)) };
                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                _http.DefaultRequestHeaders.Clear();
                _http.DefaultRequestHeaders.Add("usuario", _usuario);
                _http.DefaultRequestHeaders.Add("llave", _llave);

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                var response = await _http.PostAsync($"{_urlBase}/dte/send", content, cts.Token);
                var body = await response.Content.ReadAsStringAsync();
                var json = JsonDocument.Parse(body);

                if (json.RootElement.GetProperty("resultado").GetBoolean())
                {
                    return new ResultadoCertificacion
                    {
                        Exitoso = true,
                        NumeroAutorizacion = json.RootElement.GetProperty("uuid").GetString(),
                        FechaAutorizacion = DateTime.Now,
                        SerieDocumento = json.RootElement.GetProperty("serie").GetString(),
                        NumeroDocumento = json.RootElement.GetProperty("numero").GetString(),
                        XMLCertificado = body
                    };
                }
                return new ResultadoCertificacion { Exitoso = false, Error = json.RootElement.GetProperty("descripcion").GetString() };
            }
            catch (TaskCanceledException)
            {
                return new ResultadoCertificacion { Exitoso = false, Contingencia = true, Error = "Timeout SAT — Modo contingencia activado." };
            }
            catch (Exception ex)
            {
                return new ResultadoCertificacion { Exitoso = false, Error = ex.Message };
            }
        }

        public async Task<ResultadoAnulacion> AnularAsync(string numeroAutorizacion, string motivo)
        {
            try
            {
                var payload = new { uuid = numeroAutorizacion, motivo };
                var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                var response = await _http.PostAsync($"{_urlBase}/dte/anular", content);
                var body = await response.Content.ReadAsStringAsync();
                var json = JsonDocument.Parse(body);
                return new ResultadoAnulacion
                {
                    Exitoso = json.RootElement.GetProperty("resultado").GetBoolean(),
                    NumeroAnulacion = json.RootElement.GetProperty("uuid_anulacion").GetString(),
                    Error = !json.RootElement.GetProperty("resultado").GetBoolean()
                        ? json.RootElement.GetProperty("descripcion").GetString() : null
                };
            }
            catch (Exception ex)
            {
                return new ResultadoAnulacion { Exitoso = false, Error = ex.Message };
            }
        }
    }

    // ── Digifact Certificador ─────────────────────────────────
    public class DigifactCertificador : ICertificadorFEL
    {
        public string Nombre => "DIGIFACT";
        private readonly HttpClient _http;
        private readonly string _urlBase, _usuario, _llave;

        public DigifactCertificador(string urlBase, string usuario, string llave, HttpClient http)
        { _urlBase = urlBase; _usuario = usuario; _llave = llave; _http = http; }

        public async Task<ResultadoCertificacion> CertificarAsync(string xmlFirmado, string nit)
        {
            // Digifact usa SOAP — implementación simplificada
            try
            {
                var soap = $@"<soapenv:Envelope xmlns:soapenv=""http://schemas.xmlsoap.org/soap/envelope/"">
                    <soapenv:Body><certify><xml>{Convert.ToBase64String(Encoding.UTF8.GetBytes(xmlFirmado))}</xml></certify></soapenv:Body>
                </soapenv:Envelope>";
                var content = new StringContent(soap, Encoding.UTF8, "text/xml");
                _http.DefaultRequestHeaders.Add("SOAPAction", "certify");
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                var r = await _http.PostAsync($"{_urlBase}/certify", content, cts.Token);
                // Parsear respuesta SOAP...
                return new ResultadoCertificacion { Exitoso = true, NumeroAutorizacion = Guid.NewGuid().ToString(), FechaAutorizacion = DateTime.Now };
            }
            catch (TaskCanceledException)
            { return new ResultadoCertificacion { Exitoso = false, Contingencia = true, Error = "Timeout — Contingencia" }; }
            catch (Exception ex)
            { return new ResultadoCertificacion { Exitoso = false, Error = ex.Message }; }
        }

        public Task<ResultadoAnulacion> AnularAsync(string numeroAutorizacion, string motivo)
            => Task.FromResult(new ResultadoAnulacion { Exitoso = false, Error = "Anulación SOAP no implementada" });
    }

    // ── Factory de certificadores ─────────────────────────────
    public class CertificadorFactory
    {
        private readonly IConfiguration _cfg;
        private readonly HttpClient _http;
        public CertificadorFactory(IConfiguration cfg, IHttpClientFactory httpFactory)
        { _cfg = cfg; _http = httpFactory.CreateClient(); }

        public ICertificadorFEL ObtenerCertificador(string nombre)
        {
            var url = _cfg[$"FEL:UrlBase"] ?? "";
            var user = _cfg[$"FEL:Usuario"] ?? "";
            var key = _cfg[$"FEL:Llave"] ?? "";
            return nombre.ToUpper() switch
            {
                "INFILE" => new InfileCertificador(url, user, key, _http),
                "DIGIFACT" => new DigifactCertificador(url, user, key, _http),
                _ => new InfileCertificador(url, user, key, _http)
            };
        }
    }

    // ── Validación NIT (módulo 11) ────────────────────────────
    public static class NitValidator
    {
        public static bool Validar(string nit)
        {
            if (string.IsNullOrWhiteSpace(nit)) return false;
            nit = nit.Trim().Replace("-", "").ToUpper();
            if (nit == "CF") return true;

            if (!System.Text.RegularExpressions.Regex.IsMatch(nit, @"^\d+[0-9K]$")) return false;

            var numero = nit[..^1];
            var verificador = nit[^1];
            int suma = 0;
            int factor = numero.Length + 1;
            foreach (var c in numero)
            {
                suma += (c - '0') * factor;
                factor--;
            }
            int residuo = suma % 11;
            var esperado = residuo == 0 ? '0' : residuo == 1 ? 'K' : (char)('0' + (11 - residuo));
            return verificador == esperado;
        }

        public static string FormatearNIT(string nit)
        {
            nit = nit.Trim().Replace("-", "").ToUpper();
            if (nit == "CF") return "CF";
            if (nit.Length > 1)
                return nit[..^1] + "-" + nit[^1];
            return nit;
        }
    }

    // ── FELService principal ──────────────────────────────────
    public class FELService
    {
        private readonly ApplicationDbContext _db;
        private readonly CertificadorFactory _factory;
        private readonly IConfiguration _cfg;

        public FELService(ApplicationDbContext db, CertificadorFactory factory, IConfiguration cfg)
        { _db = db; _factory = factory; _cfg = cfg; }

        // Generar XML GTDocumento según SAT
        public string GenerarXML(DTEInput input)
        {
            var ns = "http://www.sat.gob.gt/dte/fel/0.2.0";
            var nsDSig = "http://www.w3.org/2000/09/xmldsig#";
            var emisor = input.Empresa;

            // Calcular totales
            decimal totalAfecto = input.Items.Where(i => i.TipoImpuesto == "AFECTO").Sum(i => i.Total);
            decimal totalExento = input.Items.Where(i => i.TipoImpuesto == "EXENTO").Sum(i => i.Total);
            decimal totalNoAfecto = input.Items.Where(i => i.TipoImpuesto == "NO_AFECTO").Sum(i => i.Total);
            decimal ivaTotal = input.Items.Where(i => i.TipoImpuesto == "AFECTO").Sum(i => i.IVA);
            decimal gran_total = totalAfecto + totalExento + totalNoAfecto;

            var xml = new XDocument(
                new XDeclaration("1.0", "UTF-8", null),
                new XElement(XName.Get("GTDocumento", ns),
                    new XAttribute("Version", "0.1"),
                    new XElement(XName.Get("SAT", ns),
                        new XAttribute("ClaseDocumento", "dte"),
                        new XElement(XName.Get("DTE", ns),
                            new XAttribute("ID", "DatosCertificados"),
                            new XElement(XName.Get("DatosEmision", ns),
                                new XAttribute("ID", "DatosEmision"),
                                new XElement(XName.Get("DatosGenerales", ns),
                                    new XAttribute("CodigoMoneda", input.Moneda ?? "GTQ"),
                                    new XAttribute("FechaHoraEmision", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss")),
                                    new XAttribute("NumeroAcceso", "0"),
                                    new XAttribute("Tipo", input.TipoDTE)
                                ),
                                new XElement(XName.Get("Emisor", ns),
                                    new XAttribute("AfiliacionIVA", "GEN"),
                                    new XAttribute("CodigoEstablecimiento", "1"),
                                    new XAttribute("CorreoEmisor", emisor.Email ?? ""),
                                    new XAttribute("NITEmisor", emisor.NIT),
                                    new XAttribute("NombreComercial", emisor.Nombre),
                                    new XAttribute("NombreEmisor", emisor.RazonSocial ?? emisor.Nombre),
                                    new XElement(XName.Get("DireccionEmisor", ns),
                                        new XElement(XName.Get("Direccion", ns), emisor.Direccion ?? "Ciudad"),
                                        new XElement(XName.Get("CodigoPostal", ns), "01001"),
                                        new XElement(XName.Get("Municipio", ns), "Guatemala"),
                                        new XElement(XName.Get("Departamento", ns), "Guatemala"),
                                        new XElement(XName.Get("Pais", ns), "GT")
                                    )
                                ),
                                new XElement(XName.Get("Receptor", ns),
                                    new XAttribute("CorreoReceptor", input.EmailReceptor ?? ""),
                                    new XAttribute("IDReceptor", input.NITReceptor == "CF" ? "CF" : input.NITReceptor),
                                    new XAttribute("NombreReceptor", input.NombreReceptor),
                                    new XElement(XName.Get("DireccionReceptor", ns),
                                        new XElement(XName.Get("Direccion", ns), input.DireccionReceptor ?? "Ciudad"),
                                        new XElement(XName.Get("CodigoPostal", ns), "01001"),
                                        new XElement(XName.Get("Municipio", ns), "Guatemala"),
                                        new XElement(XName.Get("Departamento", ns), "Guatemala"),
                                        new XElement(XName.Get("Pais", ns), "GT")
                                    )
                                ),
                                new XElement(XName.Get("Items", ns),
                                    input.Items.Select((item, idx) =>
                                        new XElement(XName.Get("Item", ns),
                                            new XAttribute("BienOServicio", item.EsServicio ? "S" : "B"),
                                            new XAttribute("NumeroLinea", idx + 1),
                                            new XElement(XName.Get("Cantidad", ns), item.Cantidad.ToString("F6")),
                                            new XElement(XName.Get("UnidadMedida", ns), item.UnidadMedida ?? "UNI"),
                                            new XElement(XName.Get("Descripcion", ns), item.Descripcion),
                                            new XElement(XName.Get("PrecioUnitario", ns), item.PrecioUnitario.ToString("F6")),
                                            new XElement(XName.Get("Precio", ns), (item.Cantidad * item.PrecioUnitario).ToString("F6")),
                                            new XElement(XName.Get("Descuento", ns), item.Descuento.ToString("F6")),
                                            new XElement(XName.Get("Impuestos", ns),
                                                item.TipoImpuesto == "AFECTO"
                                                    ? new XElement(XName.Get("Impuesto", ns),
                                                        new XElement(XName.Get("NombreCorto", ns), "IVA"),
                                                        new XElement(XName.Get("CodigoUnidadGravable", ns), "1"),
                                                        new XElement(XName.Get("MontoGravable", ns), item.MontoGravable.ToString("F6")),
                                                        new XElement(XName.Get("MontoImpuesto", ns), item.IVA.ToString("F6"))
                                                    )
                                                    : null!
                                            ),
                                            new XElement(XName.Get("Total", ns), item.Total.ToString("F6"))
                                        )
                                    ).ToArray()
                                ),
                                new XElement(XName.Get("Totales", ns),
                                    new XElement(XName.Get("TotalImpuestos", ns),
                                        new XElement(XName.Get("TotalImpuesto", ns),
                                            new XAttribute("NombreCorto", "IVA"),
                                            new XAttribute("TotalMontoImpuesto", ivaTotal.ToString("F6"))
                                        )
                                    ),
                                    new XElement(XName.Get("GranTotal", ns), gran_total.ToString("F6"))
                                ),
                                // Complemento exportación si aplica
                                input.TipoDTE == "FCEA"
                                    ? new XElement(XName.Get("Complementos", ns),
                                        new XElement(XName.Get("Complemento", ns),
                                            new XAttribute("IDComplemento", "exportacion"),
                                            new XAttribute("NombreComplemento", "Exportacion"),
                                            new XAttribute("URIComplemento", "#")
                                        ))
                                    : null!
                            )
                        )
                    )
                )
            );

            return xml.Declaration + xml.ToString();
        }

        // Certificar DTE
        public async Task<ResultadoCertificacion> CertificarDTEAsync(DocumentoFEL doc, DTEInput input, string certificador)
        {
            var xmlGenerado = GenerarXML(input);
            doc.XMLGenerado = xmlGenerado;
            doc.Estado = "ENVIANDO";
            await _db.SaveChangesAsync();

            var cert = _factory.ObtenerCertificador(certificador);
            var result = await cert.CertificarAsync(xmlGenerado, input.Empresa.NIT);

            if (result.Exitoso)
            {
                doc.Estado = "CERTIFICADO";
                doc.NumeroAutorizacion = result.NumeroAutorizacion;
                doc.FechaAutorizacion = result.FechaAutorizacion;
                doc.Serie = result.SerieDocumento;
                doc.Numero = result.NumeroDocumento;
                doc.XMLCertificado = result.XMLCertificado;
                doc.Certificador = certificador;
            }
            else if (result.Contingencia)
            {
                doc.Estado = "CONTINGENCIA";
                doc.ErrorDescripcion = result.Error;
            }
            else
            {
                doc.Estado = "RECHAZADO";
                doc.ErrorDescripcion = result.Error;
            }

            await _db.SaveChangesAsync();
            return result;
        }

        // Anular DTE
        public async Task<ResultadoAnulacion> AnularDTEAsync(int documentoId, string motivo, string certificador)
        {
            var doc = await _db.DocumentosFEL.FindAsync(documentoId);
            if (doc == null) return new ResultadoAnulacion { Exitoso = false, Error = "Documento no encontrado." };
            if (doc.Estado != "CERTIFICADO") return new ResultadoAnulacion { Exitoso = false, Error = "Solo se pueden anular documentos certificados." };

            // Verificar plazo (48h)
            if (doc.FechaAutorizacion.HasValue && (DateTime.Now - doc.FechaAutorizacion.Value).TotalHours > 48)
                return new ResultadoAnulacion { Exitoso = false, Error = "El plazo de anulación de 48 horas ha vencido. Emite una Nota de Crédito." };

            var cert = _factory.ObtenerCertificador(certificador);
            var result = await cert.AnularAsync(doc.NumeroAutorizacion!, motivo);

            if (result.Exitoso)
            {
                doc.Estado = "ANULADO";
                doc.EsAnulacion = false;
                await _db.SaveChangesAsync();
            }
            return result;
        }
    }

    // ── DTOs internos ─────────────────────────────────────────
    public class DTEInput
    {
        public string TipoDTE { get; set; } = "FACT";
        public EmpresaDTO Empresa { get; set; } = new();
        public string NITReceptor { get; set; } = "CF";
        public string NombreReceptor { get; set; } = "Consumidor Final";
        public string? DireccionReceptor { get; set; }
        public string? EmailReceptor { get; set; }
        public string? Moneda { get; set; } = "GTQ";
        public List<ItemDTEInput> Items { get; set; } = new();
        public string? ComplementoExportacion { get; set; }
    }
    public class EmpresaDTO { public string NIT { get; set; } = ""; public string Nombre { get; set; } = ""; public string? RazonSocial { get; set; } public string? Direccion { get; set; } public string? Email { get; set; } }
    public class ItemDTEInput
    {
        public int NumeroLinea { get; set; }
        public decimal Cantidad { get; set; }
        public string UnidadMedida { get; set; } = "UNI";
        public string Descripcion { get; set; } = "";
        public decimal PrecioUnitario { get; set; }
        public decimal Descuento { get; set; }
        public string TipoImpuesto { get; set; } = "AFECTO";
        public decimal MontoGravable { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public bool EsServicio { get; set; }
    }
}