using System;
using System.IO;
using System.Windows.Forms;

namespace Practica_zimina
{
    /// <summary>
    /// Блокировка системы при отсутствии активности пользователя (задание 04 УП.02).
    ///
    /// Отсчёт идёт в фоновом потоке (System.Threading.Timer), поэтому он
    /// работает независимо от состояния окон: даже если пользователь сидит
    /// в другой форме, таймер продолжает считать время бездействия.
    ///
    /// Активность фиксируется по сообщениям ввода (клавиатура, кнопки мыши,
    /// колесо). Обычное движение мыши активностью не считается — иначе
    /// блокировка никогда не наступала бы.
    /// </summary>
    public static class IdleManager
    {
        private static System.Threading.Timer _timer;
        private static readonly object _sync = new object();

        // Время последней активности пользователя.
        private static DateTime _lastActivity = DateTime.Now;

        private static bool _started;
        private static bool _locked;
        private static bool _filterAdded;

        // Окно, через которое можно вернуться в поток интерфейса
        // (таймер блокировки работает в фоновом потоке).
        private static Form _uiAnchor;

        /// <summary>Вызывается, когда время бездействия истекло.</summary>
        public static event Action OnTimeout;

        // Временный порог для проверки (кнопка «Проверить блокировку»).
        private static int _timeoutOverride = 0;

        /// <summary>Время бездействия в секундах (берётся из настроек).</summary>
        public static int TimeoutSeconds
        {
            get
            {
                if (_timeoutOverride > 0) return _timeoutOverride;
                return AppSettings.IdleTimeoutSeconds;
            }
        }

        /// <summary>Сколько секунд прошло с последней активности.</summary>
        public static double IdleSeconds
        {
            get
            {
                lock (_sync)
                {
                    return (DateTime.Now - _lastActivity).TotalSeconds;
                }
            }
        }

        /// <summary>Сколько секунд осталось до блокировки (0 — уже пора).</summary>
        public static int RemainingSeconds
        {
            get
            {
                int left = TimeoutSeconds - (int)IdleSeconds;
                return left < 0 ? 0 : left;
            }
        }

        /// <summary>Запускает наблюдение за активностью пользователя.</summary>
        public static void Start()
        {
            Reset();

            // Окно для выхода в поток интерфейса ищем позже, когда оно
            // точно будет (при запуске окон может ещё не быть).

            lock (_sync)
            {
                if (_started) return;
                _started = true;
            }

            if (!_filterAdded)
            {
                Application.AddMessageFilter(new ActivityFilter());
                _filterAdded = true;
            }

            Log("старт отсчёта бездействия, порог " + TimeoutSeconds + " с");

            _timer = new System.Threading.Timer(OnTick, null, 1000, 1000);
        }

        /// <summary>
        /// Запускает отсчёт с заданным порогом (в секундах) — используется
        /// для проверки механизма блокировки без ожидания.
        /// </summary>
        public static void StartWithTimeout(int seconds)
        {
            _timeoutOverride = seconds;
            Start();
        }

        /// <summary>Останавливает наблюдение.</summary>
        public static void Stop()
        {
            lock (_sync)
            {
                if (!_started) return;
                _started = false;
            }

            System.Threading.Timer timer = _timer;
            _timer = null;
            if (timer != null) timer.Dispose();
        }

        /// <summary>Создаёт журнал при запуске программы.</summary>
        public static void WriteStartupLog()
        {
            Log("программа запущена");
        }

        /// <summary>Сбрасывает счётчик ожидания (например, сразу после входа).</summary>
        public static void Reset()
        {
            lock (_sync)
            {
                _locked = false;
                _lastActivity = DateTime.Now;
            }
        }

        /// <summary>Регистрирует действие пользователя.</summary>
        public static void NotifyActivity()
        {
            lock (_sync)
            {
                _lastActivity = DateTime.Now;
            }
        }

        private static void OnTick(object state)
        {
            bool fire = false;

            lock (_sync)
            {
                if (!_started || _locked) return;

                int timeout = TimeoutSeconds;
                double idle = (DateTime.Now - _lastActivity).TotalSeconds;

                Log("бездействие " + idle.ToString("F0") + " с, порог " + timeout + " с");

                if (idle >= timeout)
                {
                    _locked = true;
                    fire = true;
                }
            }

            if (!fire) return;

            Action handler = OnTimeout;
            if (handler == null) return;

            // Блокировка меняет окна — выполнять её нужно в потоке интерфейса.
            Form anchor = _uiAnchor;
            if (anchor == null || anchor.IsDisposed)
            {
                anchor = FindAnyForm();
                _uiAnchor = anchor;
            }

            if (anchor != null && !anchor.IsDisposed && anchor.InvokeRequired)
            {
                try
                {
                    anchor.BeginInvoke(new Action(delegate { SafeFire(handler); }));
                }
                catch
                {
                    SafeFire(handler);
                }
                return;
            }

            SafeFire(handler);
        }

        private static void SafeFire(Action handler)
        {
            try
            {
                handler();
            }
            catch (Exception ex)
            {
                Log("ОШИБКА блокировки: " + ex.Message);
                try
                {
                    MessageBox.Show("Ошибка блокировки по бездействию:\n" + ex.Message,
                        "Блокировка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            }
        }

        /// <summary>Находит любое открытое окно программы.</summary>
        private static Form FindAnyForm()
        {
            foreach (Form form in Application.OpenForms)
            {
                if (!form.IsDisposed) return form;
            }
            return null;
        }

        /// <summary>Пишет отладочный журнал, чтобы можно было понять, работает ли механизм.</summary>
        private static void Log(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + " " + message + Environment.NewLine;

            WriteToFile(line, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Practica_zimina", "idle.log"));

            // Вторая копия — рядом с exe, чтобы файл было легко найти.
            WriteToFile(line, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "idle.log"));
        }

        private static void WriteToFile(string line, string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.AppendAllText(path, line);
            }
            catch
            {
                // Журнал — вспомогательный, его ошибка не важна
            }
        }

        /// <summary>
        /// Перехватывает сообщения ввода с клавиатуры и мыши,
        /// чтобы зафиксировать активность пользователя.
        /// </summary>
        private class ActivityFilter : IMessageFilter
        {
            public bool PreFilterMessage(ref Message m)
            {
                switch (m.Msg)
                {
                    case 0x0100: // WM_KEYDOWN
                    case 0x0101: // WM_KEYUP
                    case 0x0102: // WM_CHAR
                    case 0x0201: // WM_LBUTTONDOWN
                    case 0x0202: // WM_LBUTTONUP
                    case 0x0203: // WM_LBUTTONDBLCLK
                    case 0x0204: // WM_RBUTTONDOWN
                    case 0x0205: // WM_RBUTTONUP
                    case 0x0207: // WM_MBUTTONDOWN
                    case 0x0208: // WM_MBUTTONUP
                    case 0x0285: // WM_MOUSEWHEEL
                        NotifyActivity();
                        break;
                }

                return false;
            }
        }
    }
}
