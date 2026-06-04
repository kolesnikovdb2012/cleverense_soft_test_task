using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace LogNormalizer
{
    public class LogEntry
    {
        public string RawDate { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public string? CallerMethod { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public static class LogParser
    {
        private static readonly Dictionary<string, string> LevelNormalization = new Dictionary<string, string>
        {
            { "INFORMATION", "INFO" },
            { "WARNING", "WARN" }
        };

        private static readonly HashSet<string> ValidLevels = new HashSet<string>
        {
            "INFO", "WARN", "ERROR", "DEBUG"
        };

        public static bool TryParseFormat1(string line, out LogEntry? entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(line))
                return false;

            string[] parts = line.Split(' ', 4, StringSplitOptions.None);
            if (parts.Length < 4)
                return false;

            string datePart = parts[0];
            string timePart = parts[1];
            string levelPart = parts[2];
            string messagePart = parts[3];

            if (!DateTime.TryParseExact(datePart, "dd.MM.yyyy", null,
                    System.Globalization.DateTimeStyles.None, out _))
                return false;

            if (!DateTime.TryParseExact(timePart, "HH:mm:ss.fff", null,
                    System.Globalization.DateTimeStyles.None, out _))
                return false;

            string? normalizedLevel = NormalizeLevel(levelPart);
            if (normalizedLevel == null)
                return false;

            if (string.IsNullOrWhiteSpace(messagePart))
                return false;

            entry = new LogEntry
            {
                RawDate = datePart,
                Time = timePart,
                Level = normalizedLevel,
                CallerMethod = null,
                Message = messagePart
            };
            return true;
        }

        public static bool TryParseFormat2(string line, out LogEntry? entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(line))
                return false;

            string[] parts = line.Split('|');
            if (parts.Length < 5)
                return false;

            string dateTimePart = parts[0].Trim();
            string levelPart = parts[1].Trim();
            string methodPart = parts[3].Trim();
            string messagePart = parts[4].TrimStart();

            int spaceIndex = dateTimePart.IndexOf(' ');
            if (spaceIndex < 0)
                return false;
            string datePart = dateTimePart.Substring(0, spaceIndex);
            string timePart = dateTimePart.Substring(spaceIndex + 1);

            if (!DateTime.TryParseExact(datePart, "yyyy-MM-dd", null,
                    System.Globalization.DateTimeStyles.None, out _))
                return false;

            if (!DateTime.TryParseExact(timePart, new[] { "HH:mm:ss.fff", "HH:mm:ss.ffff" }, null,
                    System.Globalization.DateTimeStyles.None, out _))
                return false;

            string? normalizedLevel = NormalizeLevel(levelPart);
            if (normalizedLevel == null)
                return false;

            if (string.IsNullOrWhiteSpace(methodPart))
                return false;

            if (string.IsNullOrWhiteSpace(messagePart))
                return false;

            entry = new LogEntry
            {
                RawDate = datePart,
                Time = timePart,
                Level = normalizedLevel,
                CallerMethod = methodPart,
                Message = messagePart
            };
            return true;
        }

        public static string? NormalizeLevel(string level)
        {
            if (string.IsNullOrWhiteSpace(level))
                return null;

            string cleaned = level.Trim().ToUpperInvariant();

            if (LevelNormalization.TryGetValue(cleaned, out string? normalized))
                return normalized;

            if (ValidLevels.Contains(cleaned))
                return cleaned;

            return null;
        }
    }

    public static class LogNormalizerTester
    {
        private static readonly string[] TestLines = new string[]
        {
            "10.03.2025 15:14:49.523 INFORMATION Версия программы: '3.4.0.48729'",
            "11.03.2025 09:00:00.100 WARNING Недостаточно памяти",
            "12.03.2025 12:00:00.000 ERROR Системная ошибка",
            "13.03.2025 16:30:00.999 DEBUG Отладочное сообщение",
            "2025-03-10 15:14:51.5882| INFO|11|MobileComputer.GetDeviceId| Код устройства: '@MINDEO-M40-D-410244015546'",
            "2025-03-11 08:20:30.1234| WARN|22|DataProcessor.Process| Превышен лимит времени",
            "Непонятная строка без формата",
            "10.13.2025 15:14:49.523 INFORMATION Неверный месяц",
            "2025-03-10 15:14:51.5882| UNKNOWN|11|Method| Сообщение",
            "",
        };

        private static readonly string[] ExpectedOutputLines = new string[]
        {
            "10-03-2025\t15:14:49.523\tINFO\tDEFAULT\tВерсия программы: '3.4.0.48729'",
            "11-03-2025\t09:00:00.100\tWARN\tDEFAULT\tНедостаточно памяти",
            "12-03-2025\t12:00:00.000\tERROR\tDEFAULT\tСистемная ошибка",
            "13-03-2025\t16:30:00.999\tDEBUG\tDEFAULT\tОтладочное сообщение",
            "10-03-2025\t15:14:51.5882\tINFO\tMobileComputer.GetDeviceId\tКод устройства: '@MINDEO-M40-D-410244015546'",
            "11-03-2025\t08:20:30.1234\tWARN\tDataProcessor.Process\tПревышен лимит времени",
        };

        /// <summary>
        /// Демонстрационный режим. Все выходные файлы сохраняются в указанную папку.
        /// </summary>
        /// <param name="resultDirectory">Папка, куда будут записаны standardized_logs.txt и problems.txt.</param>
        public static void RunDemo(string resultDirectory)
        {
            Directory.CreateDirectory(resultDirectory); // убедимся, что папка существует

            // Создаём временный лог-файл в resultDirectory
            string tempFile = Path.Combine(resultDirectory, "demo_input.log");
            File.WriteAllLines(tempFile, TestLines, Encoding.UTF8);

            string outputFile = Path.Combine(resultDirectory, "standardized_logs.txt");
            string problemsFile = Path.Combine(resultDirectory, "problems.txt");

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("\n=== Демонстрационный режим ===");
            Console.ResetColor();

            try
            {
                ProcessFile(tempFile, outputFile, problemsFile, showProgress: true, showPreview: false);

                // Вывод исходных тестовых строк
                Console.ForegroundColor = ConsoleColor.White;
                Console.WriteLine("\nИсходные тестовые строки:");
                Console.ResetColor();
                for (int i = 0; i < TestLines.Length; i++)
                {
                    string line = TestLines[i];
                    Console.Write($"[{i + 1:D2}] ");
                    Console.WriteLine(string.IsNullOrEmpty(line) ? "<пустая строка>" : line);
                }

                // Проверка результатов стандартизации
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("\nРезультат (standardized_logs.txt) и сверка с эталоном:");
                Console.ResetColor();
                if (File.Exists(outputFile))
                {
                    string[] resultLines = File.ReadAllLines(outputFile, Encoding.UTF8);
                    for (int i = 0; i < resultLines.Length; i++)
                    {
                        string expected = i < ExpectedOutputLines.Length ? ExpectedOutputLines[i] : "???";
                        bool match = resultLines[i] == expected;
                        Console.ForegroundColor = match ? ConsoleColor.Green : ConsoleColor.Red;
                        Console.Write($"  {resultLines[i].Replace("\t", "    ")}  ");
                        Console.WriteLine(match ? "✓" : $"✗ Ожидалось: {expected.Replace("\t", "    ")}");
                    }
                }
                else
                {
                    Console.WriteLine("  Файл не создан.");
                }

                // Проблемные записи
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\nПроблемные записи (problems.txt):");
                Console.ResetColor();
                if (File.Exists(problemsFile))
                {
                    string[] problems = File.ReadAllLines(problemsFile, Encoding.UTF8);
                    if (problems.Length > 0)
                        foreach (var p in problems)
                            Console.WriteLine($"  {p}");
                    else
                        Console.WriteLine("  (пусто)");
                }

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("\nФайлы сохранены:");
                Console.ResetColor();
                Console.WriteLine($"  {outputFile}");
                Console.WriteLine($"  {problemsFile}");
            }
            finally
            {
                // Удаляем временный входной файл
                if (File.Exists(tempFile))
                    File.Delete(tempFile);
            }
        }

        /// <summary>
        /// Обработка лог-файла с сохранением результата в указанные пути.
        /// </summary>
        public static void ProcessFile(string inputFilePath, string outputFilePath, string problemsFilePath,
                               bool showProgress, bool showPreview)
        {
            int totalLines = 0, successCount = 0, problemCount = 0;
            const int previewCount = 5;
            List<string> successPreviews = new List<string>();
            List<string> problemPreviews = new List<string>();

            using (StreamReader reader = new StreamReader(inputFilePath, Encoding.UTF8))
            using (StreamWriter outputWriter = new StreamWriter(outputFilePath, false, Encoding.UTF8))
            using (StreamWriter problemsWriter = new StreamWriter(problemsFilePath, false, Encoding.UTF8))
            {
                // Локальная функция для обработки валидной записи
                void ProcessEntry(LogEntry entry)
                {
                    string dateFormatted = FormatDate(entry.RawDate);
                    string method = entry.CallerMethod ?? "DEFAULT";
                    string outputLine = $"{dateFormatted}\t{entry.Time}\t{entry.Level}\t{method}\t{entry.Message}";
                    outputWriter.WriteLine(outputLine);
                    successCount++;
                    if (showPreview && successPreviews.Count < previewCount)
                        successPreviews.Add(outputLine);
                }

                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (LogParser.TryParseFormat1(line, out LogEntry? entry1) && entry1 != null)
                    {
                        ProcessEntry(entry1);
                    }
                    else if (LogParser.TryParseFormat2(line, out LogEntry? entry2) && entry2 != null)
                    {
                        ProcessEntry(entry2);
                    }
                    else
                    {
                        problemsWriter.WriteLine(line);
                        problemCount++;
                        if (showPreview && problemPreviews.Count < previewCount)
                            problemPreviews.Add(line);
                    }
                }
            }

            if (showProgress) Console.WriteLine();
            Console.WriteLine($"Обработка завершена: {totalLines} всего, {successCount} успешно, {problemCount} проблемных.");

            // Покажем превью, если нужно
            if (showPreview)
            {
                if (successPreviews.Count > 0)
                {
                    Console.WriteLine("\nПервые успешные преобразования:");
                    foreach (var preview in successPreviews)
                        Console.WriteLine($"  {preview.Replace("\t", "    ")}");
                }
                if (problemPreviews.Count > 0)
                {
                    Console.WriteLine("\nПервые проблемные записи:");
                    foreach (var preview in problemPreviews)
                        Console.WriteLine($"  {preview}");
                }
            }
        }

        private static string FormatDate(string rawDate)
        {
            if (DateTime.TryParseExact(rawDate, "dd.MM.yyyy", null,
                    System.Globalization.DateTimeStyles.None, out DateTime dt))
                return dt.ToString("dd-MM-yyyy");

            if (DateTime.TryParseExact(rawDate, "yyyy-MM-dd", null,
                    System.Globalization.DateTimeStyles.None, out dt))
                return dt.ToString("dd-MM-yyyy");

            return rawDate;
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            // Определяем папку Result в каталоге программы
            string resultDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Result");

            // Можно принять путь к файлу через аргументы командной строки, тогда меню пропускается
            if (args.Length > 0 && File.Exists(args[0]))
            {
                string inputFilePath = args[0];
                string outputFile = Path.Combine(resultDirectory, "standardized_logs.txt");
                string problemsFile = Path.Combine(resultDirectory, "problems.txt");
                Directory.CreateDirectory(resultDirectory);

                Console.WriteLine($"Обработка файла (аргумент): {inputFilePath}");
                LogNormalizerTester.ProcessFile(inputFilePath, outputFile, problemsFile, showProgress: true, showPreview: true);
                Console.WriteLine($"\nГотово. Результат: {outputFile}");
                Console.WriteLine($"Проблемные записи: {problemsFile}");
                Console.WriteLine("\nНажмите любую клавишу для выхода...");
                Console.ReadKey();
                return;
            }

            // Основное меню
            while (true)
            {
                Console.Clear();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("=== Log Normalizer ===");
                Console.ResetColor();
                Console.WriteLine("1. Демонстрационный режим");
                Console.WriteLine("2. Указать путь к файлу для обработки");
                Console.WriteLine("3. Выход");
                Console.Write("\nВыберите действие (1-3): ");

                string? choice = Console.ReadLine()?.Trim();

                switch (choice)
                {
                    case "1":
                        Directory.CreateDirectory(resultDirectory);
                        LogNormalizerTester.RunDemo(resultDirectory);
                        break;
                    case "2":
                        Console.Write("Введите полный путь к лог-файлу: ");
                        string? userPath = Console.ReadLine()?.Trim();
                        if (string.IsNullOrWhiteSpace(userPath) || !File.Exists(userPath))
                        {
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.WriteLine("Файл не найден. Проверьте путь.");
                            Console.ResetColor();
                        }
                        else
                        {
                            Directory.CreateDirectory(resultDirectory);
                            string outFile = Path.Combine(resultDirectory, "standardized_logs.txt");
                            string probFile = Path.Combine(resultDirectory, "problems.txt");
                            LogNormalizerTester.ProcessFile(userPath, outFile, probFile, showProgress: true, showPreview: true);
                            Console.WriteLine($"\nРезультат сохранён в: {outFile}");
                            Console.WriteLine($"Проблемные записи: {probFile}");
                        }
                        break;
                    case "3":
                        Console.WriteLine("Выход...");
                        return;
                    default:
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine("Неверный выбор. Нажмите 1, 2 или 3.");
                        Console.ResetColor();
                        break;
                }

                // Возврат в меню после любой операции
                if (choice == "1" || choice == "2" || choice == "3" == false)
                {
                    Console.WriteLine("\nНажмите любую клавишу для продолжения...");
                    Console.ReadKey();
                }
            }
        }
    }
}