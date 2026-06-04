using System;
using System.Text;

namespace StringCompression
{
    /// <summary>
    /// Предоставляет методы для компрессии и декомпрессии строк,
    /// состоящих из строчных латинских букв (a-z), по алгоритму RLE.
    /// </summary>
    public static class StringCompressor
    {
        /// <summary>
        /// Сжимает строку, заменяя группы последовательно идущих одинаковых символов
        /// на символ и количество повторений (если количество больше 1).
        /// Одиночные символы записываются без числа.
        /// </summary>
        /// <param name="input">Исходная строка, содержащая только символы 'a'–'z'. Может быть пустой.</param>
        /// <returns>
        /// Сжатая строка. Для пустой входной строки возвращается пустая строка.
        /// </returns>
        /// <exception cref="ArgumentNullException">Если <paramref name="input"/> равен <c>null</c>.</exception>
        /// <exception cref="ArgumentException">Если строка содержит символы вне диапазона 'a'–'z'.</exception>
        /// <example>
        /// <code>
        /// string compressed = StringCompressor.Compress("aaabbcccdde");
        /// // compressed == "a3b2c3d2e"
        /// </code>
        /// </example>
        public static string Compress(string input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (input.Length == 0)
                return string.Empty;

            ReadOnlySpan<char> span = input.AsSpan();
            var sb = new StringBuilder(input.Length);

            int count = 1;
            char current = span[0];
            ValidateChar(current);

            for (int i = 1; i < span.Length; i++)
            {
                char c = span[i];
                ValidateChar(c);

                if (c == current)
                {
                    count++;
                }
                else
                {
                    AppendGroup(sb, current, count);
                    current = c;
                    count = 1;
                }
            }
            AppendGroup(sb, current, count);

            return sb.ToString();
        }

        /// <summary>
        /// Восстанавливает исходную строку из сжатой, полученной методом <see cref="Compress"/>.
        /// Формат сжатой строки: буква, за которой может следовать положительное целое число (количество повторений).
        /// Число 0 или отсутствие буквы перед числом считаются ошибкой формата.
        /// </summary>
        /// <param name="compressed">Сжатая строка. Может быть пустой.</param>
        /// <returns>Распакованная исходная строка.</returns>
        /// <exception cref="ArgumentNullException">Если <paramref name="compressed"/> равен <c>null</c>.</exception>
        /// <exception cref="FormatException">
        /// Если формат сжатой строки нарушен: недопустимый символ (не 'a'–'z'),
        /// число равно нулю, или строка начинается с цифры.
        /// </exception>
        /// <example>
        /// <code>
        /// string decompressed = StringCompressor.Decompress("a3b2c3d2e");
        /// // decompressed == "aaabbcccdde"
        /// </code>
        /// </example>
        public static string Decompress(string compressed)
        {
            if (compressed == null)
                throw new ArgumentNullException(nameof(compressed));
            if (compressed.Length == 0)
                return string.Empty;

            ReadOnlySpan<char> span = compressed.AsSpan();
            int totalLength = 0;
            int pos = 0;
            while (pos < span.Length)
            {
                char symbol = span[pos++];
                if (!IsValidChar(symbol))
                    throw new FormatException($"Invalid character '{symbol}' at position {pos - 1}.");

                int count = 1;
                if (pos < span.Length && char.IsDigit(span[pos]))
                {
                    int start = pos;
                    while (pos < span.Length && char.IsDigit(span[pos]))
                        pos++;
                    if (!int.TryParse(span[start..pos], out count) || count == 0)
                        throw new FormatException($"Invalid count at position {start}.");
                }

                totalLength += count;
            }

            return string.Create(totalLength, compressed, (chars, state) =>
            {
                ReadOnlySpan<char> src = state.AsSpan();
                int writePos = 0;
                int readPos = 0;
                while (readPos < src.Length)
                {
                    char symbol = src[readPos++];
                    int count = 1;
                    if (readPos < src.Length && char.IsDigit(src[readPos]))
                    {
                        int start = readPos;
                        while (readPos < src.Length && char.IsDigit(src[readPos]))
                            readPos++;
                        count = int.Parse(src[start..readPos]);
                    }
                    chars.Slice(writePos, count).Fill(symbol);
                    writePos += count;
                }
            });
        }

        /// <summary>
        /// Добавляет в <see cref="StringBuilder"/> очередную группу: символ и,
        /// если количество больше 1, его числовое представление.
        /// </summary>
        /// <param name="sb">Построитель строки для накопления результата.</param>
        /// <param name="symbol">Символ группы (гарантированно допустимый).</param>
        /// <param name="count">Количество повторений символа (не менее 1).</param>
        private static void AppendGroup(StringBuilder sb, char symbol, int count)
        {
            sb.Append(symbol);
            if (count > 1)
                sb.Append(count);
        }
        /// <summary>
        /// Проверяет, является ли символ строчной латинской буквой (a–z).
        /// </summary>
        /// <param name="c">Проверяемый символ.</param>
        /// <returns><c>true</c>, если символ в диапазоне 'a'–'z'; иначе <c>false</c>.</returns>
        private static bool IsValidChar(char c) => c is >= 'a' and <= 'z';
        /// <summary>
        /// Выбрасывает исключение <see cref="ArgumentException"/>, если символ
        /// не является допустимой строчной латинской буквой.
        /// </summary>
        /// <param name="c">Проверяемый символ.</param>
        /// <exception cref="ArgumentException">Символ не принадлежит диапазону 'a'–'z'.</exception>
        private static void ValidateChar(char c)
        {
            if (!IsValidChar(c))
                throw new ArgumentException($"String contains invalid character: '{c}'. Only 'a'-'z' allowed.");
        }
    }


    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8; // для корректного отображения символов

            while (true)
            {
                Console.WriteLine("\nВведите строку из строчных латинских букв (a-z) или 'exit' для выхода:");
                string input = Console.ReadLine() ?? "";

                if (string.Equals(input, "exit", StringComparison.OrdinalIgnoreCase))
                    break;

                if (string.IsNullOrEmpty(input))
                {
                    Console.WriteLine("Пустая строка. Попробуйте снова.");
                    continue;
                }

                try
                {
                    string compressed = StringCompressor.Compress(input);
                    string decompressed = StringCompressor.Decompress(compressed);

                    Console.WriteLine($"Исходная:      {input}");
                    Console.WriteLine($"Сжатая:        {compressed}");
                    Console.WriteLine($"Распакованная: {decompressed}");
                    Console.WriteLine($"Совпадает?     {input == decompressed}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка: {ex.Message}");
                }
            }
        }
    }
}