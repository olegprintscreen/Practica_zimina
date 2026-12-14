using System;
using System.Windows.Forms;

namespace Practica_zimina
{
    static class Program
    {
        /// <summary>
        /// Главная точка входа для приложения.
        /// При старте проверяется доступ к СУБД (задание 01 УП.02),
        /// при необходимости пользователь попадает на форму настроек.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Журнал создаётся сразу при запуске — чтобы его можно было найти
            // даже до входа в систему.
            IdleManager.WriteStartupLog();

            // Контроль бездействия пользователя (задание 04)
            IdleManager.OnTimeout += LockSystem;

            // Отсчёт начинается сразу при запуске программы
            IdleManager.Start();

            if (!PrepareDatabase())
                return;

            Authorization auth = new Authorization();
            Application.Run(auth);
        }

        /// <summary>
        /// Проверка подключения к СУБД. Если подключение не удалось —
        /// предлагаем настроить строку подключения (хост, логин, пароль).
        /// Если базы данных нет — предлагаем её создать.
        /// </summary>
        private static bool PrepareDatabase()
        {
            while (true)
            {
                string error;

                if (DbInitializer.CanConnect(out error))
                {
                    string dbError;
                    if (DbInitializer.DatabaseExists(out dbError))
                    {
                        try
                        {
                            DbInitializer.EnsureSchema(true);
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Не удалось подготовить структуру базы данных:\n" + ex.Message,
                                "База данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                        return true;
                    }

                    DialogResult create = MessageBox.Show(
                        "База данных «" + AppSettings.DbName + "» на сервере не найдена.\n" +
                        "Создать её вместе с таблицами?",
                        "База данных", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                    if (create == DialogResult.Yes)
                    {
                        string createError = DbInitializer.CreateDatabase();
                        if (string.IsNullOrEmpty(createError))
                            continue;

                        MessageBox.Show("Не удалось создать базу данных:\n" + createError,
                            "База данных", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }

                    if (!AskSettings())
                        return false;
                    continue;
                }

                MessageBox.Show(
                    "Не удалось подключиться к системе управления базами данных.\n" +
                    "Проверьте настройки подключения.\n\n" + error,
                    "Ошибка подключения", MessageBoxButtons.OK, MessageBoxIcon.Error);

                if (!AskSettings())
                    return false;
            }
        }

        /// <summary>
        /// Открывает форму настроек подключения.
        /// true — пользователь сохранил настройки, false — отказался.
        /// </summary>
        private static bool AskSettings()
        {
            using (SettingsForm form = new SettingsForm())
            {
                return form.ShowDialog() == DialogResult.OK;
            }
        }

        /// <summary>
        /// Блокировка системы при бездействии: закрываем рабочие окна
        /// и отправляем пользователя на форму авторизации.
        /// </summary>
        private static void LockSystem()
        {
            Session.IsLocked = true;

            // Снимок списка открытых окон: закрывать их прямо во время
            // перебора нельзя — коллекция меняется и перебор падает.
            System.Collections.Generic.List<Form> forms =
                new System.Collections.Generic.List<Form>();
            Authorization auth = null;

            foreach (Form form in Application.OpenForms)
            {
                if (form is Authorization)
                {
                    if (auth == null) auth = form as Authorization;
                    continue;
                }
                forms.Add(form);
            }

            foreach (Form form in forms)
            {
                try { form.Close(); }
                catch { }
            }

            Session.UserId = -1;
            Session.Login = "";
            Session.Fio = "";
            Session.Role = "";
            Session.MenuForm = null;

            // Возвращаем пользователя на уже открытую форму авторизации
            // (она просто была скрыта при входе) либо создаём новую.
            if (auth == null) auth = new Authorization();
            auth.Show();
            auth.BringToFront();
            auth.WindowState = FormWindowState.Normal;

            // Сбрасываем счётчик бездействия — пользователь снова активен.
            IdleManager.Reset();

            Session.IsLocked = false;

            MessageBox.Show("Система заблокирована из-за бездействия пользователя.\n" +
                "Введите логин и пароль для продолжения работы.",
                "Блокировка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
