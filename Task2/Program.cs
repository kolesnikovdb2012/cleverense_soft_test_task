using System;
using System.Threading;
using System.Threading.Tasks;

namespace ThreadSafeServer
{
    /// <summary>
    /// Потокобезопасный статический "сервер" с разделяемым счётчиком.
    /// Читатели работают параллельно, писатели — строго последовательно.
    /// </summary>
    public static class Server
    {
        /// <summary>
        /// Разделяемый счётчик, к которому осуществляется потокобезопасный доступ.
        /// </summary>
        private static int _count = 0;
        /// <summary>
        /// Примитив синхронизации «блокировка чтения-записи».
        /// 
        /// <para><b>Режим чтения</b> (<see cref="ReaderWriterLockSlim.EnterReadLock"/>) допускает
        /// одновременный вход нескольких потоков при отсутствии активной записи.</para>
        /// <para><b>Режим записи</b> (<see cref="ReaderWriterLockSlim.EnterWriteLock"/>) является
        /// эксклюзивным: поток-писатель ожидает завершения всех текущих чтений и других записей,
        /// а новые читатели блокируются до выхода писателя.</para>
        /// </summary>
        private static readonly ReaderWriterLockSlim _rwLock = new ReaderWriterLockSlim();

        /// <summary>
        /// Потокобезопасно возвращает текущее значение счётчика.
        /// Может вызываться параллельно множеством потоков без взаимных блокировок.
        /// </summary>
        /// <returns>Актуальное значение счётчика.</returns>
        /// <remarks>
        /// Использует блокировку чтения: <see cref="ReaderWriterLockSlim.EnterReadLock"/>.
        /// При наличии активного писателя вызов блокируется до освобождения блокировки записи.
        public static int GetCount()
        {
            _rwLock.EnterReadLock();
            try
            {
                return _count;
            }
            finally
            {
                _rwLock.ExitReadLock();
            }
        }

        /// <summary>
        /// Потокобезопасно добавляет указанное значение к счётчику.
        /// Все вызовы этого метода выполняются строго последовательно.
        /// Пока выполняется запись, читатели ожидают её завершения.
        /// </summary>
        /// <param name="value">Добавляемое значение (может быть отрицательным).</param>
        /// <remarks>
        /// Использует блокировку записи: <see cref="ReaderWriterLockSlim.EnterWriteLock"/>.
        /// Поток ожидает завершения всех активных чтений и других записей.
        /// Метод максимально короткий (только атомарное сложение) для минимизации времени удержания блокировки.
        /// </remarks>
        public static void AddToCount(int value)
        {
            _rwLock.EnterWriteLock();
            try
            {
                _count += value;
            }
            finally
            {
                _rwLock.ExitWriteLock();
            }
        }

        /// <summary>
        /// Демонстрационная версия записи, удерживающая эксклюзивную блокировку
        /// заданное время для наглядной демонстрации ожидания читателей.
        /// </summary>
        /// <param name="writerId">Идентификатор писателя (для логирования).</param>
        /// <param name="value">Добавляемое значение.</param>
        /// <param name="delayMs">Искусственная задержка в миллисекундах внутри критической секции.</param>
        /// <remarks>
        /// <para>Метод выводит диагностические сообщения <b>внутри</b> блокировки,
        /// поэтому в консоли никогда не появятся одновременно два «НАЧАЛ запись»
        /// от разных писателей — это гарантирует последовательность.</para>
        /// <para>В продуктовом коде длительная блокировка записи недопустима;
        /// здесь она используется исключительно для демонстрации.</para>
        /// </remarks>
        public static void PerformLongWrite(int writerId, int value, int delayMs)
        {
            Console.WriteLine($"[Writer {writerId}] ожидает доступ к серверу...");

            _rwLock.EnterWriteLock();
            try
            {
                Console.WriteLine($"[Writer {writerId}] >>> НАЧАЛ запись (блокировка на {delayMs} мс)");
                _count += value;
                Thread.Sleep(delayMs); // имитация долгой работы
                Console.WriteLine($"[Writer {writerId}] <<< ЗАВЕРШИЛ запись");
            }
            finally
            {
                _rwLock.ExitWriteLock();
            }
        }
    }

    /// <summary>
    /// Консольная демонстрация.
    /// Запускает читателей и писателей, наглядно показывая синхронизацию.
    /// </summary>
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=== Сервер с ReaderWriterLockSlim ===");
            Console.WriteLine("3 читателя (каждые 100 мс), 2 писателя (раз в 2 сек, удерживают блокировку 800 мс)");
            Console.WriteLine("Легенда: 'ожидает доступ' — писатель в очереди; 'НАЧАЛ' — вошёл в блокировку.\n");

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            CancellationToken token = cts.Token;

            // Читатели
            Task[] readers = new Task[3];
            for (int i = 0; i < readers.Length; i++)
            {
                int id = i + 1;
                readers[i] = Task.Run(() => ReaderLoop(id, token), token);
            }

            // Писатели
            Task[] writers = new Task[2];
            for (int i = 0; i < writers.Length; i++)
            {
                int id = i + 1;
                writers[i] = Task.Run(() => WriterLoop(id, token), token);
            }

            try
            {
                Task.WhenAll(readers).Wait();
                Task.WhenAll(writers).Wait();
            }
            catch (AggregateException ex) when (ex.InnerException is OperationCanceledException)
            {
                // Ожидаемое завершение по таймауту
            }

            Console.WriteLine($"\nИтоговый счётчик: {Server.GetCount()}");
        }

        /// <summary>
        /// Цикл работы потока-читателя.
        /// Периодически вызывает <see cref="Server.GetCount"/> и выводит результат.
        /// Замеряет общее время операции (включая возможное ожидание блокировки).
        /// </summary>
        /// <param name="id">Условный номер читателя для логов.</param>
        /// <param name="token">Токен для остановки цикла.</param>
        private static void ReaderLoop(int id, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                var start = DateTime.Now;
                int value = Server.GetCount();
                var elapsed = DateTime.Now - start;

                Console.WriteLine($"[Reader {id}] Count = {value,4}   (операция: {elapsed.TotalMilliseconds:F2} мс)");

                try
                {
                    Task.Delay(100, token).Wait(token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            Console.WriteLine($"[Reader {id}] остановлен.");
        }

        /// <summary>
        /// Цикл работы потока-писателя.
        /// Раз в 2 секунды выполняет длительную демонстрационную запись.
        /// </summary>
        /// <param name="id">Условный номер писателя для логов.</param>
        /// <param name="token">Токен для остановки цикла.</param>
        private static void WriterLoop(int id, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    Task.Delay(2000, token).Wait(token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                // Вызываем метод, который сам управляет логированием внутри блокировки
                Server.PerformLongWrite(id, 1, 800);
            }
            Console.WriteLine($"[Writer {id}] остановлен.");
        }
    }
}