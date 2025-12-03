using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace PublicHolidayTracker
{
    public class Holiday
    {
        public string date { get; set; }
        public string localName { get; set; }
        public string name { get; set; }
        public string countryCode { get; set; }
        public bool @fixed { get; set; }
        public bool global { get; set; }
    }

    class Program
    {
        private static readonly int[] SupportedYears = { 2023, 2024, 2025 };
        private const string BaseUrl = "https://date.nager.at/api/v3/PublicHolidays";

        static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.Title = "PublicHolidayTracker";

            using var httpClient = new HttpClient();

            var holidaysByYear = await LoadAllHolidaysAsync(httpClient);

            if (!holidaysByYear.Any())
            {
                Console.WriteLine("API'den veri alınamadı.");
                Console.ReadKey();
                return;
            }

            RunMenu(holidaysByYear);
        }

        private static async Task<Dictionary<int, List<Holiday>>> LoadAllHolidaysAsync(HttpClient httpClient)
        {
            var result = new Dictionary<int, List<Holiday>>();

            foreach (var year in SupportedYears)
            {
                try
                {
                    var holidays = await FetchHolidaysForYearAsync(httpClient, year);
                    result[year] = holidays;
                }
                catch
                {
                    result[year] = new List<Holiday>();
                }
            }

            return result;
        }

        private static async Task<List<Holiday>> FetchHolidaysForYearAsync(HttpClient httpClient, int year)
        {
            var url = $"{BaseUrl}/{year}/TR";
            var response = await httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var holidays = JsonSerializer.Deserialize<List<Holiday>>(json, options);
            return holidays ?? new List<Holiday>();
        }

        private static void RunMenu(Dictionary<int, List<Holiday>> holidaysByYear)
        {
            while (true)
            {
                ShowMenu();

                Console.Write("Seçiminiz: ");
                var choice = Console.ReadLine();

                Console.WriteLine();

                switch (choice)
                {
                    case "1":
                        ShowHolidaysByYear(holidaysByYear);
                        break;
                    case "2":
                        SearchByDate(holidaysByYear);
                        break;
                    case "3":
                        SearchByName(holidaysByYear);
                        break;
                    case "4":
                        ShowAllHolidays(holidaysByYear);
                        break;
                    case "5":
                        return;
                    default:
                        Console.WriteLine("Geçersiz seçim.");
                        break;
                }

                Console.WriteLine();
                Console.WriteLine("Devam etmek için bir tuşa basın...");
                Console.ReadKey();
                Console.Clear();
            }
        }

        private static void ShowMenu()
        {
            Console.WriteLine("===== PublicHolidayTracker =====");
            Console.WriteLine("1. Tatil listesini göster (yıl seçmeli)");
            Console.WriteLine("2. Tarihe göre tatil ara (gg-aa formatı)");
            Console.WriteLine("3. İsme göre tatil ara");
            Console.WriteLine("4. Tüm tatilleri 3 yıl boyunca göster (2023–2025)");
            Console.WriteLine("5. Çıkış");
            Console.WriteLine();
        }

        private static void ShowHolidaysByYear(Dictionary<int, List<Holiday>> holidaysByYear)
        {
            Console.Write("Yıl giriniz (2023, 2024 veya 2025): ");
            var input = Console.ReadLine();

            if (!int.TryParse(input, out var year) || !holidaysByYear.ContainsKey(year))
            {
                Console.WriteLine("Geçersiz yıl.");
                return;
            }

            var holidays = holidaysByYear[year];

            if (holidays.Count == 0)
            {
                Console.WriteLine("Bu yıl için veri bulunamadı.");
                return;
            }

            PrintHolidayList(holidays, year);
        }

        private static void SearchByDate(Dictionary<int, List<Holiday>> holidaysByYear)
        {
            Console.Write("Tarih giriniz (gg-aa): ");
            var input = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(input) ||
                !DateTime.TryParseExact(input, "dd-MM", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date))
            {
                Console.WriteLine("Geçersiz tarih.");
                return;
            }

            var day = date.Day;
            var month = date.Month;

            var matches = holidaysByYear
                .SelectMany(kvp => kvp.Value.Select(h => new { Year = kvp.Key, Holiday = h }))
                .Where(x =>
                {
                    var holidayDate = ParseHolidayDate(x.Holiday.date);
                    return holidayDate.HasValue &&
                           holidayDate.Value.Day == day &&
                           holidayDate.Value.Month == month;
                })
                .OrderBy(x => x.Year)
                .ToList();

            if (!matches.Any())
            {
                Console.WriteLine("Bu tarihte tatil bulunamadı.");
                return;
            }

            foreach (var item in matches)
            {
                PrintHolidayLine(item.Year, item.Holiday);
            }
        }

        private static void SearchByName(Dictionary<int, List<Holiday>> holidaysByYear)
        {
            Console.Write("Tatil adı giriniz: ");
            var input = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(input))
            {
                Console.WriteLine("Geçersiz giriş.");
                return;
            }

            var keyword = input.Trim().ToLowerInvariant();

            var matches = holidaysByYear
                .SelectMany(kvp => kvp.Value.Select(h => new { Year = kvp.Key, Holiday = h }))
                .Where(x =>
                    (!string.IsNullOrEmpty(x.Holiday.localName) &&
                     x.Holiday.localName.ToLowerInvariant().Contains(keyword)) ||
                    (!string.IsNullOrEmpty(x.Holiday.name) &&
                     x.Holiday.name.ToLowerInvariant().Contains(keyword)))
                .OrderBy(x => x.Year)
                .ThenBy(x => ParseHolidayDate(x.Holiday.date))
                .ToList();

            if (!matches.Any())
            {
                Console.WriteLine("Bu isimde tatil bulunamadı.");
                return;
            }

            foreach (var item in matches)
            {
                PrintHolidayLine(item.Year, item.Holiday);
            }
        }

        private static void ShowAllHolidays(Dictionary<int, List<Holiday>> holidaysByYear)
        {
            var all = holidaysByYear
                .OrderBy(kvp => kvp.Key)
                .SelectMany(kvp => kvp.Value.Select(h => new { Year = kvp.Key, Holiday = h }))
                .OrderBy(x => x.Year)
                .ThenBy(x => ParseHolidayDate(x.Holiday.date));

            foreach (var item in all)
            {
                PrintHolidayLine(item.Year, item.Holiday);
            }
        }

        private static void PrintHolidayList(IEnumerable<Holiday> holidays, int year)
        {
            foreach (var h in holidays.OrderBy(h => ParseHolidayDate(h.date)))
            {
                PrintHolidayLine(year, h);
            }
        }

        private static void PrintHolidayLine(int year, Holiday holiday)
        {
            var holidayDate = ParseHolidayDate(holiday.date);

            var dateText = holidayDate.HasValue
                ? holidayDate.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
                : holiday.date;

            Console.WriteLine($"{dateText} - {holiday.localName} ({holiday.name}) - Yıl: {year}");
        }

        private static DateTime? ParseHolidayDate(string dateString)
        {
            if (string.IsNullOrWhiteSpace(dateString))
                return null;

            if (DateTime.TryParse(dateString, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date;

            return null;
        }
    }
}
