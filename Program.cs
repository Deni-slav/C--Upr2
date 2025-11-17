using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace UPR2_FilesAndData
{
  
    public class Location
    {
        [JsonPropertyName("lat")] public double Lat { get; set; }
        [JsonPropertyName("lng")] public double Lng { get; set; }
    }

    public class Contact
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
    }

    public class XmlLink
    {
        public string FromTag { get; set; } = "";
        public string? FromId { get; set; }
        public string Attr { get; set; } = "";
        public string ToTag { get; set; } = "";
        public string ToId { get; set; } = "";
    }

    class Program
    {
        static void Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            while (true)
            {
                Console.WriteLine("\n=== Упражнение №2 – Меню ===");
                Console.WriteLine("1) Географски координати -> JSON (input-01.txt -> locations.json)");
                Console.WriteLine("2) Телефонни контакти -> XML (input-02.txt -> contacts.xml)");
                Console.WriteLine("3) Четене на .dae/.xml връзки -> JSON граф (input-03.dae -> graph.json)");
                Console.WriteLine("0) Изход");
                Console.Write("Избери опция: ");
                var key = Console.ReadLine();
                      
                try
                {
                    switch (key)
                    {
                        case "1":
                            Task1_GeoToJson("input-01.txt", "locations.json");
                            break;
                        case "2":
                            Task2_ContactsToXml("input-02.txt", "contacts.xml");
                            break;
                        case "3":
                            Task3_XmlLinksToJson("input-03.dae", "graph.json");
                            break;
                        case "0":
                            return;
                        default:
                            Console.WriteLine("Невалиден избор.");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("⚠ Грешка: " + ex.Message);
                }
            }
        }

      
        static void Task1_GeoToJson(string inputFile, string outJson)
        {
            if (!File.Exists(inputFile))
                throw new FileNotFoundException($"Липсва {inputFile} до .exe файла.");

            var text = File.ReadAllText(inputFile).Trim();


            if (System.Text.RegularExpressions.Regex.IsMatch(
                text, @"-?\d+(\.\d+)?,-?\d+(\.\d+)?;"))
                {   
                text = text.Replace(";", "|||").Replace(",", ";").Replace("|||", ",");
                }

            var pairs = text.Split(',', StringSplitOptions.RemoveEmptyEntries);


            var list = new List<Location>();
            foreach (var p in pairs)
            {
                var parts = p.Trim().Split(';', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2) throw new FormatException($"Невалидна двойка: '{p}'");
                if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat))
                    throw new FormatException($"Невалидна ширина: '{parts[0]}'");
                if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lng))
                    throw new FormatException($"Невалидна дължина: '{parts[1]}'");

                list.Add(new Location { Lat = lat, Lng = lng });
            }

            var json = JsonSerializer.Serialize(list, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(outJson, json);
            Console.WriteLine($"Записах {outJson}. Копирай съдържанието и го сложи в google-maps.html в променливата locations[].");
        }

        static void Task2_ContactsToXml(string inputFile, string outXml)
        {
            if (!File.Exists(inputFile))
                throw new FileNotFoundException($"Липсва {inputFile} до .exe файла.");

            var lines = File.ReadAllLines(inputFile)
                .Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

            var phoneRx = new Regex(@"\+359[\s\-]*\d{3}[\s\-]*\d{2}[\s\-]*\d{2}");
            var idRx    = new Regex(@"\b\d{3}\b");
            var nameRx  = new Regex(@"[А-Яа-яЁёЙйЩщЪъЬьЮюЯя\.\- ]+");

            var contacts = new List<Contact>();

            foreach (var raw in lines)
            {
                var line = raw.Trim();

                var phoneMatch = phoneRx.Match(line);
                if (!phoneMatch.Success) throw new FormatException($"Няма валиден телефон в ред: {line}");
                var phone = NormalizePhone(phoneMatch.Value);

                var idMatch = idRx.Match(line);
                if (!idMatch.Success) throw new FormatException($"Няма трицифрен ID в ред: {line}");
                var id = int.Parse(idMatch.Value);

               
                var cleaned = line.Replace(phoneMatch.Value, " ").Replace(idMatch.Value, " ");
                var nameMatch = nameRx.Match(cleaned);
                if (!nameMatch.Success) throw new FormatException($"Няма кирилическо име в ред: {line}");
                var name = nameMatch.Value.Trim().Trim('-', '.');

                contacts.Add(new Contact { Id = id, Name = name, Phone = phone });
            }

        
            var x = new XElement("contacts",
                contacts.Select(c =>
                    new XElement("contact",
                        new XAttribute("id", c.Id),
                        new XElement("name", c.Name),
                        new XElement("phone", c.Phone)
                    )
                )
            );

            var doc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), x);
            doc.Save(outXml);
            Console.WriteLine($"Готово: {outXml}");
        }

        static string NormalizePhone(string phone)
        {
            var digits = Regex.Replace(phone, @"\s|-", " ").Trim();
            var d = Regex.Replace(digits, @"\s+", ""); 
            if (!d.StartsWith("+359")) return phone.Trim();
            var rest = d.Substring(4);
            if (rest.Length != 7) return "+359 " + rest; 
            return $"+359 {rest.Substring(0, 3)} {rest.Substring(3, 2)} {rest.Substring(5, 2)}";
        }

    
        static void Task3_XmlLinksToJson(string inputXml, string outJson)
        {
            if (!File.Exists(inputXml))
                throw new FileNotFoundException($"Липсва {inputXml} до .exe файла.");

            var doc = XDocument.Load(inputXml);

            var byId = doc.Descendants()
                          .Where(e => e.Attribute("id") != null)
                          .ToDictionary(e => e.Attribute("id")!.Value, e => e);

            var links = new List<XmlLink>();

            foreach (var el in doc.Descendants())
            {
                foreach (var a in el.Attributes())
                {
                    var val = a.Value;
                    if (val.StartsWith("#") && val.Length > 1)
                    {
                        var targetId = val.Substring(1);
                        if (byId.TryGetValue(targetId, out var target))
                        {
                            links.Add(new XmlLink
                            {
                                FromTag = el.Name.LocalName,
                                FromId  = el.Attribute("id")?.Value,
                                Attr    = a.Name.LocalName,
                                ToTag   = target.Name.LocalName,
                                ToId    = targetId
                            });
                        }
                    }
                }
            }

            var json = JsonSerializer.Serialize(links, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(outJson, json);
            Console.WriteLine($" Записах {outJson} (списък от връзки Attr „#id“ между тагове).");
        }
    }
}
