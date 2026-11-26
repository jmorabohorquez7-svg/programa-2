using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace ContadorLocPsp
{
    public class DetalleParte
    {
        public string NombreParte { get; set; } = string.Empty;
        public int LocParte { get; set; }
        public int CantidadMetodos { get; set; }
    }

    public class ReporteLoc
    {
        public string Archivo { get; set; } = string.Empty;
        public int TotalLoc { get; set; }
        public List<DetalleParte> Partes { get; set; } = new List<DetalleParte>();
    }

    public class AnalizadorLocCSharp
    {
        private static readonly HashSet<string> PalabrasClaveControl = new HashSet<string>
        {
            "if", "for", "while", "switch", "case"
        };

        public ReporteLoc AnalizarArchivo(string rutaArchivo)
        {
            if (string.IsNullOrWhiteSpace(rutaArchivo))
            {
                throw new ArgumentException("La ruta del archivo no puede estar vacia.", nameof(rutaArchivo));
            }

            if (!File.Exists(rutaArchivo))
            {
                throw new FileNotFoundException("El archivo a analizar no existe.", rutaArchivo);
            }

            var reporte = new ReporteLoc
            {
                Archivo = Path.GetFileName(rutaArchivo)
            };

            DetalleParte? parteActual = null;
            bool enComentarioBloque = false;

            foreach (string lineaCruda in File.ReadLines(rutaArchivo))
            {
                string linea = LimpiarLiteralesYComentarios(lineaCruda.Trim(), ref enComentarioBloque);

                if (string.IsNullOrWhiteSpace(linea) || linea == "{" || linea == "}")
                {
                    continue;
                }

                int locEnLinea = 0;

                // Detectar declaracion de clase (inicio de parte)
                Match matchClase = Regex.Match(linea, @"\bclass\s+([A-Za-z_][A-Za-z0-9_]*)");
                if (matchClase.Success)
                {
                    parteActual = new DetalleParte
                    {
                        NombreParte = matchClase.Groups[1].Value
                    };
                    reporte.Partes.Add(parteActual);
                    locEnLinea++;
                }
                else
                {
                    // Detectar declaracion de metodo dentro de una clase
                    if (parteActual != null && EsDeclaracionMetodo(linea))
                    {
                        parteActual.CantidadMetodos++;
                        locEnLinea++;
                    }

                    // Contar sentencias terminadas en ';'
                    int cantidadPuntoYComa = ContarCaracter(linea, ';');
                    locEnLinea += cantidadPuntoYComa;

                    // Contar palabras clave de control (if, for, while, switch, case)
                    MatchCollection coincidenciasPalabras = Regex.Matches(linea, @"\b(if|for|while|switch|case)\b");
                    foreach (Match m in coincidenciasPalabras)
                    {
                        if (PalabrasClaveControl.Contains(m.Value))
                        {
                            locEnLinea++;
                        }
                    }

                    // Si no se sumo por sentencia, palabra clave o firma de metodo, y es instruccion logica (ej. firma/encabezado)
                    if (locEnLinea == 0 && !linea.StartsWith("namespace ") && !linea.StartsWith("using "))
                    {
                        locEnLinea = 1;
                    }
                }

                if (locEnLinea > 0)
                {
                    reporte.TotalLoc += locEnLinea;
                    if (parteActual != null && !matchClase.Success)
                    {
                        parteActual.LocParte += locEnLinea;
                    }
                }
            }

            return reporte;
        }

        private static string LimpiarLiteralesYComentarios(string linea, ref bool enComentarioBloque)
        {
            var resultado = new System.Text.StringBuilder();
            bool enCadena = false;
            bool enCaracter = false;

            for (int i = 0; i < linea.Length; i++)
            {
                char actual = linea[i];
                char siguiente = (i + 1 < linea.Length) ? linea[i + 1] : '\0';

                if (enComentarioBloque)
                {
                    if (actual == '*' && siguiente == '/')
                    {
                        enComentarioBloque = false;
                        i++;
                    }
                    continue;
                }

                if (enCadena)
                {
                    if (actual == '\\' && i + 1 < linea.Length)
                    {
                        i++;
                        continue;
                    }
                    if (actual == '"')
                    {
                        enCadena = false;
                    }
                    resultado.Append(' ');
                    continue;
                }

                if (enCaracter)
                {
                    if (actual == '\\' && i + 1 < linea.Length)
                    {
                        i++;
                        continue;
                    }
                    if (actual == '\'')
                    {
                        enCaracter = false;
                    }
                    resultado.Append(' ');
                    continue;
                }

                if (actual == '/' && siguiente == '/')
                {
                    break;
                }

                if (actual == '/' && siguiente == '*')
                {
                    enComentarioBloque = true;
                    i++;
                    continue;
                }

                if (actual == '"')
                {
                    enCadena = true;
                    resultado.Append(' ');
                    continue;
                }

                if (actual == '\'')
                {
                    enCaracter = true;
                    resultado.Append(' ');
                    continue;
                }

                resultado.Append(actual);
            }

            return resultado.ToString().Trim();
        }

        private static bool EsDeclaracionMetodo(string linea)
        {
            if (linea.EndsWith(";"))
            {
                return false;
            }

            if (Regex.IsMatch(linea, @"^\s*(if|for|foreach|while|switch|catch)\b"))
            {
                return false;
            }

            return Regex.IsMatch(linea, @"\b(public|private|protected|internal|static|virtual|override|async)\b.*\([^;]*\)\s*$");
        }

        private static int ContarCaracter(string texto, char objetivo)
        {
            int contador = 0;
            foreach (char c in texto)
            {
                if (c == objetivo)
                {
                    contador++;
                }
            }
            return contador;
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== CONTADOR DE LOC LOGICAS (PSP0.1 - PROGRAMA 2) ===\n");
            Console.Write("Ingresa la ruta del archivo .cs a analizar: ");
            string? ruta = Console.ReadLine()?.Trim().Trim('"');

            if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
            {
                Console.WriteLine("\n[Error] Ruta invalida o el archivo no existe.");
                return;
            }

            try
            {
                var analizador = new AnalizadorLocCSharp();
                ReporteLoc reporte = analizador.AnalizarArchivo(ruta);

                Console.WriteLine($"\nArchivo : {reporte.Archivo}");
                Console.WriteLine($"Total LOC: {reporte.TotalLoc}\n");

                if (reporte.Partes.Count > 0)
                {
                    Console.WriteLine("Desglose por clase / parte:");
                    foreach (var parte in reporte.Partes)
                    {
                        Console.WriteLine($" - {parte.NombreParte}: {parte.LocParte} LOC | Metodos: {parte.CantidadMetodos}");
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                Console.WriteLine("\n[Error] No tienes permisos para leer el archivo.");
            }
            catch (IOException ex)
            {
                Console.WriteLine($"\n[Error] No se pudo leer el archivo: {ex.Message}");
            }
        }
    }
}
