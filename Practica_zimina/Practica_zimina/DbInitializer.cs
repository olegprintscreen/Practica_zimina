using System;
using System.Collections.Generic;
using MySql.Data.MySqlClient;

namespace Practica_zimina
{
    /// <summary>
    /// Проверка и подготовка базы данных (задания 01 и 06 УП.02).
    /// Создаёт базу (если её нет), недостающие таблицы и переводит
    /// старые пароли в хеши SHA-256.
    /// </summary>
    public static class DbInitializer
    {
        /// <summary>Проверяет, что к базе можно подключиться.</summary>
        public static bool CanConnect(out string error)
        {
            error = "";
            try
            {
                using (MySqlConnection conn = new MySqlConnection(AppSettings.ConnectionString))
                {
                    conn.Open();
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Есть ли база данных на сервере.</summary>
        public static bool DatabaseExists(out string error)
        {
            error = "";
            try
            {
                using (MySqlConnection conn = new MySqlConnection(AppSettings.ServerConnectionString))
                {
                    conn.Open();

                    using (MySqlCommand cmd = new MySqlCommand(
                        "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME = @db", conn))
                    {
                        cmd.Parameters.AddWithValue("@db", AppSettings.DbName);
                        object result = cmd.ExecuteScalar();
                        return Convert.ToInt32(result) > 0;
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Создаёт базу данных, если её ещё нет.
        /// Возвращает текст ошибки, если создать не удалось.
        /// </summary>
        public static string CreateDatabase()
        {
            try
            {
                using (MySqlConnection conn = new MySqlConnection(AppSettings.ServerConnectionString))
                {
                    conn.Open();

                    using (MySqlCommand cmd = new MySqlCommand(
                        "CREATE DATABASE IF NOT EXISTS `" + AppSettings.DbName +
                        "` CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci", conn))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                return "";
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// Создаёт все таблицы (если их нет) и наполняет базу
        /// демонстрационными данными, если она пустая.
        /// </summary>
        public static void EnsureSchema(bool fillSampleData)
        {
            using (MySqlConnection conn = new MySqlConnection(AppSettings.ConnectionString))
            {
                conn.Open();

                Execute(conn, "CREATE TABLE IF NOT EXISTS Role (" +
                    "idRole INT AUTO_INCREMENT PRIMARY KEY, " +
                    "Title VARCHAR(50) NOT NULL UNIQUE)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS User (" +
                    "idUser INT AUTO_INCREMENT PRIMARY KEY, " +
                    "login VARCHAR(32) NOT NULL UNIQUE, " +
                    "password VARCHAR(64) NOT NULL, " +
                    "FIO VARCHAR(150) NOT NULL, " +
                    "role_id INT NOT NULL)");

                // Таблица могла быть создана старой версией программы,
                // где колонка password была короче 64 символов.
                // Расширяем её, иначе не поместится хеш SHA-256.
                TryExecute(conn, "ALTER TABLE User MODIFY password VARCHAR(64) NOT NULL");
                TryExecute(conn, "ALTER TABLE User MODIFY login VARCHAR(32) NOT NULL");
                TryExecute(conn, "ALTER TABLE User MODIFY FIO VARCHAR(150) NOT NULL");

                Execute(conn, "CREATE TABLE IF NOT EXISTS Brand (" +
                    "idBrand INT AUTO_INCREMENT PRIMARY KEY, " +
                    "name VARCHAR(100) NOT NULL)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS Model (" +
                    "idModel INT AUTO_INCREMENT PRIMARY KEY, " +
                    "name VARCHAR(100) NOT NULL, " +
                    "brand_id INT NOT NULL)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS Supplier (" +
                    "idSupplier INT AUTO_INCREMENT PRIMARY KEY, " +
                    "name VARCHAR(150) NOT NULL, " +
                    "address VARCHAR(255) NOT NULL, " +
                    "phone VARCHAR(20) NOT NULL)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS Customer (" +
                    "idCustomer INT AUTO_INCREMENT PRIMARY KEY, " +
                    "name VARCHAR(150) NOT NULL, " +
                    "phone VARCHAR(20) NOT NULL)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS Phone (" +
                    "idPhone INT AUTO_INCREMENT PRIMARY KEY, " +
                    "model_id INT NOT NULL, " +
                    "brand_id INT NOT NULL, " +
                    "price DECIMAL(10,2) NOT NULL DEFAULT 0, " +
                    "Stock_quantity INT NOT NULL DEFAULT 0, " +
                    "supplier_id INT NOT NULL, " +
                    "phone_image LONGBLOB NULL)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS Sale (" +
                    "idSale INT AUTO_INCREMENT PRIMARY KEY, " +
                    "phone_id INT NOT NULL, " +
                    "customer_id INT NOT NULL, " +
                    "quantity INT NOT NULL DEFAULT 1, " +
                    "total_price DECIMAL(10,2) NOT NULL DEFAULT 0, " +
                    "user_id INT NOT NULL, " +
                    "sale_date DATETIME NOT NULL, " +
                    "status VARCHAR(30) NOT NULL DEFAULT 'Выполнена')");

                Execute(conn, "CREATE TABLE IF NOT EXISTS orders (" +
                    "idOrder INT AUTO_INCREMENT PRIMARY KEY, " +
                    "customer_id INT NOT NULL, " +
                    "user_id INT NOT NULL, " +
                    "order_date DATETIME NOT NULL, " +
                    "total_price DECIMAL(10,2) NOT NULL DEFAULT 0)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS order_item (" +
                    "idItem INT AUTO_INCREMENT PRIMARY KEY, " +
                    "order_id INT NOT NULL, " +
                    "phone_id INT NOT NULL, " +
                    "quantity INT NOT NULL DEFAULT 1, " +
                    "price DECIMAL(10,2) NOT NULL DEFAULT 0, " +
                    "total_price DECIMAL(10,2) NOT NULL DEFAULT 0)");

                // Процедуры списания товара (задание 06)
                Execute(conn, "CREATE TABLE IF NOT EXISTS WriteOff (" +
                    "idWriteOff INT AUTO_INCREMENT PRIMARY KEY, " +
                    "user_id INT NOT NULL, " +
                    "writeoff_date DATETIME NOT NULL, " +
                    "document_no VARCHAR(50) NOT NULL, " +
                    "reason VARCHAR(255) NOT NULL, " +
                    "total_sum DECIMAL(12,2) NOT NULL DEFAULT 0)");

                Execute(conn, "CREATE TABLE IF NOT EXISTS WriteOffItem (" +
                    "idWriteOffItem INT AUTO_INCREMENT PRIMARY KEY, " +
                    "writeoff_id INT NOT NULL, " +
                    "phone_id INT NOT NULL, " +
                    "quantity INT NOT NULL DEFAULT 0, " +
                    "price DECIMAL(10,2) NOT NULL DEFAULT 0, " +
                    "sum DECIMAL(12,2) NOT NULL DEFAULT 0)");

                // Внешние ключи добавляем отдельно — на случай, если таблицы уже были созданы
                // Описание товара для витрины (задание 05)
                TryExecute(conn, "ALTER TABLE Phone ADD COLUMN description VARCHAR(255) NULL");

                TryExecute(conn, "ALTER TABLE User ADD FOREIGN KEY (role_id) REFERENCES Role(idRole)");

                if (fillSampleData)
                    FillSampleData(conn);

                MigratePasswords(conn);
            }
        }

        /// <summary>
        /// Старые пароли в базе хранились открытым текстом.
        /// Переводим их в хеш SHA-256 при первом запуске.
        /// </summary>
        public static void MigratePasswords(MySqlConnection conn)
        {
            List<long> ids = new List<long>();
            List<string> plain = new List<string>();

            using (MySqlCommand cmd = new MySqlCommand("SELECT idUser, password FROM User", conn))
            using (MySqlDataReader reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    string value = reader["password"] == null ? "" : reader["password"].ToString();
                    if (PasswordHasher.IsHash(value)) continue;

                    ids.Add(Convert.ToInt64(reader["idUser"]));
                    plain.Add(value);
                }
            }

            for (int i = 0; i < ids.Count; i++)
            {
                using (MySqlCommand cmd = new MySqlCommand(
                    "UPDATE User SET password = @p WHERE idUser = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@p", PasswordHasher.Hash(plain[i]));
                    cmd.Parameters.AddWithValue("@id", ids[i]);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Наполняет пустую базу демонстрационными данными.</summary>
        private static void FillSampleData(MySqlConnection conn)
        {
            int count = Convert.ToInt32(ExecuteScalar(conn, "SELECT COUNT(*) FROM Role"));
            if (count > 0) return;

            Execute(conn, "INSERT INTO Role (Title) VALUES ('Администратор'), ('Товаровед'), ('Кассир')");

            int adminRole = RoleId(conn, "Администратор");
            int merchRole = RoleId(conn, "Товаровед");
            int cashRole = RoleId(conn, "Кассир");

            // Пароли в базе хранятся только в виде хеша
            InsertUser(conn, "admin_user", "admin123", "Иванова Мария Петровна", adminRole);
            InsertUser(conn, "merch", "merch123", "Петров Сергей Ильич", merchRole);
            InsertUser(conn, "cashier", "cash123", "Сидорова Анна Викторовна", cashRole);

            Execute(conn, "INSERT INTO Brand (name) VALUES ('Apple'), ('Samsung'), ('Xiaomi'), ('Realme')");

            int apple = BrandId(conn, "Apple");
            int samsung = BrandId(conn, "Samsung");
            int xiaomi = BrandId(conn, "Xiaomi");
            int realme = BrandId(conn, "Realme");

            InsertModel(conn, "iPhone 13", apple);
            InsertModel(conn, "iPhone 14 Pro", apple);
            InsertModel(conn, "Galaxy S22", samsung);
            InsertModel(conn, "Galaxy A54", samsung);
            InsertModel(conn, "Redmi Note 12", xiaomi);
            InsertModel(conn, "Poco X5 Pro", xiaomi);
            InsertModel(conn, "Realme 10 Pro", realme);

            Execute(conn, "INSERT INTO Supplier (name, address, phone) VALUES " +
                "('ООО «ТехноСклад»', 'г. Москва, ул. Ленина, д. 10', '84951234567'), " +
                "('ИП Кузнецов', 'г. Москва, пр-т Мира, д. 25', '84959876543')");

            int sup1 = 1, sup2 = 2;
            int countSup = Convert.ToInt32(ExecuteScalar(conn, "SELECT COUNT(*) FROM Supplier"));
            if (countSup > 0)
            {
                sup1 = SupplierId(conn, "ООО «ТехноСклад»");
                sup2 = SupplierId(conn, "ИП Кузнецов");
            }

            Execute(conn, "INSERT INTO Customer (name, phone) VALUES " +
                "('Иванов Иван Иванович', '89991234567'), " +
                "('Петрова Мария Сергеевна', '89992345678'), " +
                "('Сидоров Пётр Алексеевич', '89993456789')");

            InsertPhone(conn, ModelId(conn, "iPhone 13"), apple, 79900, 250, sup1, "Смартфон Apple iPhone 13 с экраном 6,1 дюйма и камерой 12 Мп.");
            InsertPhone(conn, ModelId(conn, "iPhone 14 Pro"), apple, 119900, 150, sup1, "Флагманский смартфон Apple iPhone 14 Pro с тройной камерой.");
            InsertPhone(conn, ModelId(conn, "Galaxy S22"), samsung, 79999, 600, sup2, "Смартфон Samsung Galaxy S22 с AMOLED-экраном 120 Гц.");
            InsertPhone(conn, ModelId(conn, "Galaxy A54"), samsung, 34999, 1200, sup2, "Смартфон Samsung Galaxy A54 с аккумулятором 5000 мА·ч.");
            InsertPhone(conn, ModelId(conn, "Redmi Note 12"), xiaomi, 24999, 40, sup2, "Бюджетный смартфон Xiaomi Redmi Note 12 с AMOLED-экраном.");
            InsertPhone(conn, ModelId(conn, "Poco X5 Pro"), xiaomi, 32999, 15, sup2, "Смартфон Xiaomi Poco X5 Pro для игр и тяжёлых приложений.");
            InsertPhone(conn, ModelId(conn, "Realme 10 Pro"), realme, 27999, 90, sup2, "Смартфон Realme 10 Pro с быстрой зарядкой 67 Вт.");
        }

        private static void InsertUser(MySqlConnection conn, string login, string password, string fio, int roleId)
        {
            using (MySqlCommand cmd = new MySqlCommand(
                "INSERT INTO User (login, password, FIO, role_id) VALUES (@l, @p, @f, @r)", conn))
            {
                cmd.Parameters.AddWithValue("@l", login);
                cmd.Parameters.AddWithValue("@p", PasswordHasher.Hash(password));
                cmd.Parameters.AddWithValue("@f", fio);
                cmd.Parameters.AddWithValue("@r", roleId);
                cmd.ExecuteNonQuery();
            }
        }

        private static void InsertModel(MySqlConnection conn, string name, int brandId)
        {
            using (MySqlCommand cmd = new MySqlCommand(
                "INSERT INTO Model (name, brand_id) VALUES (@n, @b)", conn))
            {
                cmd.Parameters.AddWithValue("@n", name);
                cmd.Parameters.AddWithValue("@b", brandId);
                cmd.ExecuteNonQuery();
            }
        }

        private static void InsertPhone(MySqlConnection conn, int modelId, int brandId,
            decimal price, int stock, int supplierId, string description)
        {
            using (MySqlCommand cmd = new MySqlCommand(
                "INSERT INTO Phone (model_id, brand_id, price, Stock_quantity, supplier_id, description) " +
                "VALUES (@m, @b, @p, @s, @sup, @d)", conn))
            {
                cmd.Parameters.AddWithValue("@m", modelId);
                cmd.Parameters.AddWithValue("@b", brandId);
                cmd.Parameters.AddWithValue("@p", price);
                cmd.Parameters.AddWithValue("@s", stock);
                cmd.Parameters.AddWithValue("@sup", supplierId);
                cmd.Parameters.AddWithValue("@d", description);
                cmd.ExecuteNonQuery();
            }
        }

        private static int RoleId(MySqlConnection conn, string title)
        {
            return Convert.ToInt32(ExecuteScalar(conn,
                "SELECT idRole FROM Role WHERE Title = '" + title + "'"));
        }

        private static int BrandId(MySqlConnection conn, string name)
        {
            return Convert.ToInt32(ExecuteScalar(conn,
                "SELECT idBrand FROM Brand WHERE name = '" + name + "'"));
        }

        private static int ModelId(MySqlConnection conn, string name)
        {
            return Convert.ToInt32(ExecuteScalar(conn,
                "SELECT idModel FROM Model WHERE name = '" + name + "'"));
        }

        private static int SupplierId(MySqlConnection conn, string name)
        {
            return Convert.ToInt32(ExecuteScalar(conn,
                "SELECT idSupplier FROM Supplier WHERE name = '" + name + "'"));
        }

        private static void Execute(MySqlConnection conn, string sql)
        {
            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        private static void TryExecute(MySqlConnection conn, string sql)
        {
            try
            {
                Execute(conn, sql);
            }
            catch
            {
                // Ключ уже существует — ничего страшного
            }
        }

        private static object ExecuteScalar(MySqlConnection conn, string sql)
        {
            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
            {
                return cmd.ExecuteScalar();
            }
        }
    }
}
