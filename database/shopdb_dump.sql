-- ---------------------------------------------------------------------------
-- Эталонный дамп базы данных shopdb
-- Автоматизированная система учёта продаж смартфонов (курсовой проект)
-- Автор: Зимина Ирина
--
-- Восстановление базы:
--   mysql -u root -p < shopdb_dump.sql
--
-- Пароли пользователей хранятся в виде хеша SHA-256 (64 символа).
-- Учётные записи:
--   admin_user / admin123 — Администратор
--   merch     / merch123 — Товаровед
--   cashier   / cash123  — Кассир
-- ---------------------------------------------------------------------------

DROP DATABASE IF EXISTS `shopdb`;
CREATE DATABASE `shopdb` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;
USE `shopdb`;

-- ------------------------------- Роли --------------------------------------
CREATE TABLE `Role` (
  `idRole` INT AUTO_INCREMENT PRIMARY KEY,
  `Title` VARCHAR(50) NOT NULL UNIQUE
) ENGINE=InnoDB;

-- ----------------------------- Пользователи --------------------------------
CREATE TABLE `User` (
  `idUser` INT AUTO_INCREMENT PRIMARY KEY,
  `login` VARCHAR(32) NOT NULL UNIQUE,
  `password` VARCHAR(64) NOT NULL,
  `FIO` VARCHAR(150) NOT NULL,
  `role_id` INT NOT NULL,
  CONSTRAINT `fk_user_role` FOREIGN KEY (`role_id`) REFERENCES `Role` (`idRole`)
) ENGINE=InnoDB;

-- ------------------------------- Бренды -------------------------------------
CREATE TABLE `Brand` (
  `idBrand` INT AUTO_INCREMENT PRIMARY KEY,
  `name` VARCHAR(100) NOT NULL
) ENGINE=InnoDB;

-- ------------------------------- Модели -------------------------------------
CREATE TABLE `Model` (
  `idModel` INT AUTO_INCREMENT PRIMARY KEY,
  `name` VARCHAR(100) NOT NULL,
  `brand_id` INT NOT NULL,
  CONSTRAINT `fk_model_brand` FOREIGN KEY (`brand_id`) REFERENCES `Brand` (`idBrand`)
) ENGINE=InnoDB;

-- ----------------------------- Поставщики -----------------------------------
CREATE TABLE `Supplier` (
  `idSupplier` INT AUTO_INCREMENT PRIMARY KEY,
  `name` VARCHAR(150) NOT NULL,
  `address` VARCHAR(255) NOT NULL,
  `phone` VARCHAR(20) NOT NULL
) ENGINE=InnoDB;

-- ------------------------------ Покупатели ----------------------------------
CREATE TABLE `Customer` (
  `idCustomer` INT AUTO_INCREMENT PRIMARY KEY,
  `name` VARCHAR(150) NOT NULL,
  `phone` VARCHAR(20) NOT NULL
) ENGINE=InnoDB;

-- -------------------------------- Товары ------------------------------------
CREATE TABLE `Phone` (
  `idPhone` INT AUTO_INCREMENT PRIMARY KEY,
  `model_id` INT NOT NULL,
  `brand_id` INT NOT NULL,
  `price` DECIMAL(10,2) NOT NULL DEFAULT 0,
  `Stock_quantity` INT NOT NULL DEFAULT 0,
  `supplier_id` INT NOT NULL,
  `phone_image` LONGBLOB NULL,
  `description` VARCHAR(255) NULL,
  CONSTRAINT `fk_phone_model` FOREIGN KEY (`model_id`) REFERENCES `Model` (`idModel`),
  CONSTRAINT `fk_phone_brand` FOREIGN KEY (`brand_id`) REFERENCES `Brand` (`idBrand`),
  CONSTRAINT `fk_phone_supplier` FOREIGN KEY (`supplier_id`) REFERENCES `Supplier` (`idSupplier`)
) ENGINE=InnoDB;

-- ------------------------------- Продажи ------------------------------------
CREATE TABLE `Sale` (
  `idSale` INT AUTO_INCREMENT PRIMARY KEY,
  `phone_id` INT NOT NULL,
  `customer_id` INT NOT NULL,
  `quantity` INT NOT NULL DEFAULT 1,
  `total_price` DECIMAL(10,2) NOT NULL DEFAULT 0,
  `user_id` INT NOT NULL,
  `sale_date` DATETIME NOT NULL,
  `status` VARCHAR(30) NOT NULL DEFAULT 'Выполнена'
) ENGINE=InnoDB;

-- --------------------------------- Заказы -----------------------------------
CREATE TABLE `orders` (
  `idOrder` INT AUTO_INCREMENT PRIMARY KEY,
  `customer_id` INT NOT NULL,
  `user_id` INT NOT NULL,
  `order_date` DATETIME NOT NULL,
  `total_price` DECIMAL(10,2) NOT NULL DEFAULT 0
) ENGINE=InnoDB;

CREATE TABLE `order_item` (
  `idItem` INT AUTO_INCREMENT PRIMARY KEY,
  `order_id` INT NOT NULL,
  `phone_id` INT NOT NULL,
  `quantity` INT NOT NULL DEFAULT 1,
  `price` DECIMAL(10,2) NOT NULL DEFAULT 0,
  `total_price` DECIMAL(10,2) NOT NULL DEFAULT 0
) ENGINE=InnoDB;

-- --------------------------- Списание товаров -------------------------------
CREATE TABLE `WriteOff` (
  `idWriteOff` INT AUTO_INCREMENT PRIMARY KEY,
  `user_id` INT NOT NULL,
  `writeoff_date` DATETIME NOT NULL,
  `document_no` VARCHAR(50) NOT NULL,
  `reason` VARCHAR(255) NOT NULL,
  `total_sum` DECIMAL(12,2) NOT NULL DEFAULT 0
) ENGINE=InnoDB;

CREATE TABLE `WriteOffItem` (
  `idWriteOffItem` INT AUTO_INCREMENT PRIMARY KEY,
  `writeoff_id` INT NOT NULL,
  `phone_id` INT NOT NULL,
  `quantity` INT NOT NULL DEFAULT 0,
  `price` DECIMAL(10,2) NOT NULL DEFAULT 0,
  `sum` DECIMAL(12,2) NOT NULL DEFAULT 0,
  CONSTRAINT `fk_woi_writeoff` FOREIGN KEY (`writeoff_id`) REFERENCES `WriteOff` (`idWriteOff`)
) ENGINE=InnoDB;

-- ------------------------------ Данные -------------------------------------
INSERT INTO `Role` (`idRole`, `Title`) VALUES
(1, 'Администратор'),
(2, 'Товаровед'),
(3, 'Кассир');

-- Пароль: SHA-256 от открытого пароля
INSERT INTO `User` (`idUser`, `login`, `password`, `FIO`, `role_id`) VALUES
(1, 'admin_user', '240be518fabd2724ddb6f04eeb1da5967448d7e831c08c8fa822809f74c720a9', 'Иванова Мария Петровна', 1),
(2, 'merch',     'fe83384bd1f5989c81b1f4c567c2afa8f422a859540d7cbd6e7dd400f39f1774', 'Петров Сергей Ильич', 2),
(3, 'cashier',   'c246650737293ddc18fc357393db78d1ecc9d1fd1af95469115e4a29f983359a', 'Сидорова Анна Викторовна', 3);

INSERT INTO `Brand` (`idBrand`, `name`) VALUES
(1, 'Apple'),
(2, 'Samsung'),
(3, 'Xiaomi'),
(4, 'Realme');

INSERT INTO `Model` (`idModel`, `name`, `brand_id`) VALUES
(1, 'iPhone 13', 1),
(2, 'iPhone 14 Pro', 1),
(3, 'Galaxy S22', 2),
(4, 'Galaxy A54', 2),
(5, 'Redmi Note 12', 3),
(6, 'Poco X5 Pro', 3),
(7, 'Realme 10 Pro', 4);

INSERT INTO `Supplier` (`idSupplier`, `name`, `address`, `phone`) VALUES
(1, 'ООО «ТехноСклад»', 'г. Москва, ул. Ленина, д. 10', '84951234567'),
(2, 'ИП Кузнецов', 'г. Москва, пр-т Мира, д. 25', '84959876543');

INSERT INTO `Customer` (`idCustomer`, `name`, `phone`) VALUES
(1, 'Иванов Иван Иванович', '89991234567'),
(2, 'Петрова Мария Сергеевна', '89992345678'),
(3, 'Сидоров Пётр Алексеевич', '89993456789');

INSERT INTO `Phone` (`idPhone`, `model_id`, `brand_id`, `price`, `Stock_quantity`, `supplier_id`, `description`) VALUES
(1, 1, 1, 79900.00,  250,  1, 'Смартфон Apple iPhone 13 с экраном 6,1 дюйма и камерой 12 Мп.'),
(2, 2, 1, 119900.00, 150,  1, 'Флагманский смартфон Apple iPhone 14 Pro с тройной камерой.'),
(3, 3, 2, 79999.00,  600,  2, 'Смартфон Samsung Galaxy S22 с AMOLED-экраном 120 Гц.'),
(4, 4, 2, 34999.00,  1200, 2, 'Смартфон Samsung Galaxy A54 с аккумулятором 5000 мА·ч.'),
(5, 5, 3, 24999.00,  40,   2, 'Бюджетный смартфон Xiaomi Redmi Note 12 с AMOLED-экраном.'),
(6, 6, 3, 32999.00,  15,   2, 'Смартфон Xiaomi Poco X5 Pro для игр и тяжёлых приложений.'),
(7, 7, 4, 27999.00,  90,   2, 'Смартфон Realme 10 Pro с быстрой зарядкой 67 Вт.');
