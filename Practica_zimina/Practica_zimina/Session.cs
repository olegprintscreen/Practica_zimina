using System;
using System.Windows.Forms;

namespace Practica_zimina
{
    /// <summary>
    /// Текущий пользователь и роль, вошедшие в систему.
    /// Нужен, чтобы формы понимали, что им разрешено делать.
    /// </summary>
    public static class Session
    {
        public static int UserId { get; set; } = -1;
        public static string Fio { get; set; } = string.Empty;
        public static string Login { get; set; } = string.Empty;

        // Роли: "Администратор", "Товаровед", "Кассир"
        public static string Role { get; set; } = string.Empty;

        // True, если система заблокирована из-за бездействия пользователя (задание 04).
        // В этом режиме закрытие рабочих окон не должно завершать приложение.
        public static bool IsLocked { get; set; }

        // Форма-меню, из которой открыли текущую форму.
        // Нужна, чтобы по кнопке «Выход» вернуться в меню, а не просто закрыть окно.
        public static Form MenuForm { get; set; }

        public static bool IsAdmin { get { return Role == "Администратор"; } }
        public static bool IsMerchandiser { get { return Role == "Товаровед"; } }
        public static bool IsCashier { get { return Role == "Кассир"; } }

        /// <summary>
        /// Права на изменение данных.
        /// Администратор — может добавлять и изменять записи во всех разделах.
        /// Товаровед — товары, поставщики, продажи.
        /// Кассир — клиенты, продажи.
        /// </summary>
        public static bool CanEdit(string section)
        {
            if (IsAdmin) return true;
            if (IsMerchandiser) return section == "products" || section == "suppliers";
            if (IsCashier) return section == "customers" || section == "sales";
            return false;
        }

        /// <summary>
        /// Право оформлять списание товаров (задание 06).
        /// Списывать товары могут товаровед и администратор.
        /// </summary>
        public static bool CanWriteOff
        {
            get { return IsAdmin || IsMerchandiser; }
        }

        /// <summary>
        /// Администратор может исправить ошибочный статус продажи.
        /// </summary>
        public static bool CanChangeSaleStatus
        {
            get { return IsAdmin; }
        }
    }
}
