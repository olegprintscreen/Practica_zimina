using System;
using System.IO;
using System.Xml.Linq;

namespace Practica_zimina
{
    /// <summary>
    /// Настройки приложения (задание 01 УП.02).
    /// Хранятся в XML-файле в профиле пользователя, поэтому сохраняются
    /// при следующих запусках программы.
    /// </summary>
    public static class AppSettings
    {
        private const string FileName = "settings.xml";

        /// <summary>Адрес сервера СУБД (хост).</summary>
        public static string Host { get; set; }

        /// <summary>Порт СУБД.</summary>
        public static int Port { get; set; }

        /// <summary>Логин учётной записи СУБД.</summary>
        public static string DbUser { get; set; }

        /// <summary>Пароль учётной записи СУБД.</summary>
        public static string DbPassword { get; set; }

        /// <summary>Имя базы данных.</summary>
        public static string DbName { get; set; }

        /// <summary>Время бездействия пользователя (секунды) — задание 04.</summary>
        public static int IdleTimeoutSeconds { get; set; }

        /// <summary>
        /// Менял ли пользователь таймут бездействия в форме настроек.
        /// Если нет — используется значение из App.config.
        /// </summary>
        public static bool IdleTimeoutSetByUser { get; set; }

        /// <summary>Логин учётной записи по умолчанию (администратор).</summary>
        public static string DefaultAdminLogin { get; set; }

        /// <summary>Пароль учётной записи по умолчанию (администратор).</summary>
        public static string DefaultAdminPassword { get; set; }

        static AppSettings()
        {
            ResetToDefaults();
            Load();
        }

        /// <summary>Значения по умолчанию (в т.ч. из App.config).</summary>
        public static void ResetToDefaults()
        {
            Host = "localhost";
            Port = 3306;
            DbUser = "root";
            DbPassword = "root";
            DbName = "shopdb";
            IdleTimeoutSeconds = 30;
            DefaultAdminLogin = "admin";
            DefaultAdminPassword = "admin";
            IdleTimeoutSetByUser = false;

            ReadFromConfig();
        }

        /// <summary>
        /// Читает значения из раздела appSettings файла App.config
        /// (так настройки можно задать прямо в проекте).
        /// </summary>
        private static void ReadFromConfig()
        {
            try
            {
                System.Collections.Specialized.NameValueCollection appSettings =
                    System.Configuration.ConfigurationManager.AppSettings;

                if (appSettings == null) return;

                string value;

                value = appSettings["DbHost"];
                if (!string.IsNullOrWhiteSpace(value)) Host = value;

                value = appSettings["DbPort"];
                int port;
                if (!string.IsNullOrWhiteSpace(value) && int.TryParse(value, out port)) Port = port;

                value = appSettings["DbUser"];
                if (!string.IsNullOrWhiteSpace(value)) DbUser = value;

                value = appSettings["DbPassword"];
                if (!string.IsNullOrWhiteSpace(value)) DbPassword = value;

                value = appSettings["DbName"];
                if (!string.IsNullOrWhiteSpace(value)) DbName = value;

                value = appSettings["IdleTimeoutSeconds"];
                int idle;
                if (!string.IsNullOrWhiteSpace(value) && int.TryParse(value, out idle) && idle > 0)
                    IdleTimeoutSeconds = idle;

                value = appSettings["DefaultAdminLogin"];
                if (!string.IsNullOrWhiteSpace(value)) DefaultAdminLogin = value;

                value = appSettings["DefaultAdminPassword"];
                if (!string.IsNullOrWhiteSpace(value)) DefaultAdminPassword = value;
            }
            catch
            {
                // Если файла App.config нет — работаем со значениями по умолчанию
            }
        }

        /// <summary>Путь к файлу настроек (в профиле пользователя).</summary>
        public static string FilePath
        {
            get
            {
                string dir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrWhiteSpace(dir))
                    dir = AppDomain.CurrentDomain.BaseDirectory;

                return Path.Combine(dir, "Practica_zimina", FileName);
            }
        }

        /// <summary>Строка подключения к базе данных с учётом настроек.</summary>
        public static string ConnectionString
        {
            get
            {
                return string.Format(
                    "server={0};port={1};user={2};password={3};database={4};",
                    Host, Port, DbUser, DbPassword, DbName);
            }
        }

        /// <summary>Строка подключения к серверу без указания базы (нужна для её создания).</summary>
        public static string ServerConnectionString
        {
            get
            {
                return string.Format(
                    "server={0};port={1};user={2};password={3};",
                    Host, Port, DbUser, DbPassword);
            }
        }

        /// <summary>Загружает настройки из файла (если файла нет — остаются значения по умолчанию).</summary>
        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;

                XDocument doc = XDocument.Load(FilePath);
                XElement root = doc.Root;
                if (root == null) return;

                string value;
                value = ReadElementValue(root, "Host");
                if (!string.IsNullOrWhiteSpace(value)) Host = value;

                value = ReadElementValue(root, "DbUser");
                if (!string.IsNullOrWhiteSpace(value)) DbUser = value;

                value = ReadElementValue(root, "DbPassword");
                if (!string.IsNullOrWhiteSpace(value)) DbPassword = value;

                value = ReadElementValue(root, "DbName");
                if (!string.IsNullOrWhiteSpace(value)) DbName = value;

                value = ReadElementValue(root, "Port");
                int number;
                if (int.TryParse(value, out number)) Port = number;

                // Таймут из файла настроек применяется только если пользователь
                // явно менял его в форме настроек. Иначе главный источник —
                // App.config (то есть значение из проекта).
                string userSet = ReadElementValue(root, "IdleTimeoutSetByUser");
                value = ReadElementValue(root, "IdleTimeoutSeconds");
                if (string.Equals(userSet, "true", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(value, out number) && number > 0)
                    IdleTimeoutSeconds = number;
            }
            catch
            {
                // Повреждённый файл настроек не должен мешать запуску программы
            }
        }

        /// <summary>Сохраняет настройки в файл.</summary>
        public static void Save()
        {
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                XElement root = new XElement("settings",
                    new XElement("Host", Host ?? ""),
                    new XElement("Port", Port.ToString()),
                    new XElement("DbUser", DbUser ?? ""),
                    new XElement("DbPassword", DbPassword ?? ""),
                    new XElement("DbName", DbName ?? ""),
                    new XElement("IdleTimeoutSeconds", IdleTimeoutSeconds.ToString()),
                    new XElement("IdleTimeoutSetByUser",
                        IdleTimeoutSetByUser ? "true" : "false"));

                new XDocument(root).Save(path);
            }
            catch (Exception ex)
            {
                throw new Exception("Не удалось сохранить настройки: " + ex.Message, ex);
            }
        }

        private static string ReadElementValue(XElement root, string name)
        {
            XElement element = root.Element(name);
            return element == null ? null : element.Value;
        }
    }
}
