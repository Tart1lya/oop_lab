using System;
using System.Collections.Generic;
using System.Linq;


namespace VendingMachineLab
{
    // Номиналы монет в копейках (например, 1 руб = 100 копеек)
    public enum Coin
    {
        One = 1,       // 1 копейка (для демонстрации)
        Ten = 10,      // 10 копеек
        Fifty = 50,    // 50 копеек
        OneRuble = 100,// 1 рубль
        TwoRuble = 200,// 2 рубля
        FiveRuble = 500,// 5 рублей
        TenRuble = 1000 // 10 рублей
    }

    public class Product
    {
        public int Id { get; }
        public string Name { get; set; }
        public int PriceCents { get; set; } // цена в копейках
        public int Quantity { get; set; }

        public Product(int id, string name, int priceCents, int quantity)
        {
            Id = id;
            Name = name;
            PriceCents = priceCents;
            Quantity = quantity;
        }

        public override string ToString()
        {
            return $"[{Id}] {Name} — {PriceCents / 100.0:F2} ₽ (x{Quantity})";
        }
    }

    // Класс для хранения количества монет каждого номинала
    public class CoinStock
    {
        private readonly Dictionary<Coin, int> _stock = new Dictionary<Coin, int>();

        public CoinStock()
        {
            foreach (Coin c in Enum.GetValues(typeof(Coin)))
                _stock[c] = 0;
        }

        public int GetCount(Coin coin) => _stock[coin];

        public void Add(Coin coin, int count = 1)
        {
            _stock[coin] += count;
        }

        public bool Remove(Coin coin, int count = 1)
        {
            if (_stock[coin] < count) return false;
            _stock[coin] -= count;
            return true;
        }

        public Dictionary<Coin, int> ToDictionary()
        {
            // Возвращаем копию
            return _stock.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }

        // Сумма денег в копейках
        public int TotalCents() => _stock.Sum(kvp => ((int)kvp.Key) * kvp.Value);

        public override string ToString()
        {
            var parts = _stock.Select(kvp => $"{(int)kvp.Key} коп. x{kvp.Value}");
            return string.Join(", ", parts);
        }
    }

    public class Transaction
    {
        // Хранит вставленные монеты текущего клиента
        private readonly Dictionary<Coin, int> _inserted = new Dictionary<Coin, int>();

        public Transaction()
        {
            foreach (Coin c in Enum.GetValues(typeof(Coin)))
                _inserted[c] = 0;
        }

        public void Insert(Coin coin)
        {
            _inserted[coin]++;
        }

        public int InsertedCents() => _inserted.Sum(kvp => ((int)kvp.Key) * kvp.Value);

        public Dictionary<Coin, int> GetInsertedCoins() => _inserted.ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

        public void Clear()
        {
            foreach (Coin c in Enum.GetValues(typeof(Coin)))
                _inserted[c] = 0;
        }
    }

    public class VendingMachine
    {
        private readonly Dictionary<int, Product> _products = new Dictionary<int, Product>();
        private readonly CoinStock _coinStock = new CoinStock();
        private int _collectedCents = 0; // деньги, собранные администрацией (в копейках)

        public VendingMachine()
        {
            // Инициализируем с демо-продуктами и монетами
            SeedProducts();
            SeedCoins();
        }

        private void SeedProducts()
        {
            AddOrUpdateProduct(new Product(1, "Шоколадка", 120, 10));
            AddOrUpdateProduct(new Product(2, "Чипсы", 85, 8));
            AddOrUpdateProduct(new Product(3, "Вода 0.5л", 70, 15));
            AddOrUpdateProduct(new Product(4, "Сок 0.33л", 150, 6));
            AddOrUpdateProduct(new Product(5, "Батончик мюсли", 95, 5));
        }

        private void SeedCoins()
        {
            // Монеты для сдачи
            _coinStock.Add(Coin.One, 200);
            _coinStock.Add(Coin.OneRuble, 200);
            _coinStock.Add(Coin.TwoRuble, 100);
            _coinStock.Add(Coin.FiveRuble, 100);
            _coinStock.Add(Coin.TenRuble, 500);
            _coinStock.Add(Coin.Fifty, 200);
            _coinStock.Add(Coin.Ten, 500);
        }

        public IEnumerable<Product> GetProducts() => _products.Values.OrderBy(p => p.Id);

        public void AddOrUpdateProduct(Product product)
        {
            _products[product.Id] = product;
        }

        public bool TryBuy(int productId, Transaction tx, out Dictionary<Coin, int> change, out string message)
        {
            change = null;
            message = string.Empty;

            if (!_products.ContainsKey(productId))
            {
                message = "Товар с таким id не найден.";
                return false;
            }

            var product = _products[productId];
            if (product.Quantity <= 0)
            {
                message = "Товара нет в наличии.";
                return false;
            }

            int inserted = tx.InsertedCents();
            if (inserted < product.PriceCents)
            {
                message = $"Недостаточно средств. Внесено {inserted / 100.0:F2} ₽, нужно {product.PriceCents / 100.0:F2} ₽.";
                return false;
            }

            int changeAmount = inserted - product.PriceCents;

            // Получаем временное объединение запасов: текущий запас + вставленные монеты (временные для расчёта сдачи)
            var combined = _coinStock.ToDictionary();
            var insertedCoins = tx.GetInsertedCoins();
            foreach (var kv in insertedCoins)
                combined[kv.Key] = combined.GetValueOrDefault(kv.Key, 0) + kv.Value;

            // Пытаемся собрать сдачу
            if (!TryMakeChange(changeAmount, combined, out var changeDict))
            {
                // Если невозможно выдать сдачу, отказываем в покупке и просим отменить или внести ровную сумму
                message = "Невозможно выдать сдачу с текущим набором монет. Отмените операцию или внесите точную сумму.";
                return false;
            }

            // Успешная продажа: обновляем внутр. состояние
            // 1) Уменьшаем количество товара
            product.Quantity -= 1;

            // 2) Добавляем вставленные монеты в сток автомата
            foreach (var kv in insertedCoins)
                _coinStock.Add(kv.Key, kv.Value);

            // 3) Вынимаем монеты, отданные в качестве сдачи из стока
            foreach (var kv in changeDict)
                _coinStock.Remove(kv.Key, kv.Value);

            // 4) Увеличиваем собранные средства на цену товара
            _collectedCents += product.PriceCents;

            change = changeDict;
            message = $"Вы получили: {product.Name}. Спасибо!";
            tx.Clear();
            return true;
        }

        // Отмена транзакции: вернуть все вставленные монеты
        public Dictionary<Coin, int> Cancel(Transaction tx)
        {
            var coins = tx.GetInsertedCoins();
            tx.Clear();
            return coins.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
        }

        // Пробуем собрать сдачу на основе доступных монет (список - словарь Coin->count)
        // Используем жадный алгоритм по убыванию номинала
        private bool TryMakeChange(int amountCents, Dictionary<Coin, int> available, out Dictionary<Coin, int> change)
        {
            change = new Dictionary<Coin, int>();
            if (amountCents == 0) return true;

            var sorted = Enum.GetValues(typeof(Coin)).Cast<Coin>().OrderByDescending(c => (int)c).ToList();
            int remaining = amountCents;

            foreach (var coin in sorted)
            {
                int value = (int)coin;
                int use = Math.Min(available.GetValueOrDefault(coin, 0), remaining / value);
                if (use > 0)
                {
                    change[coin] = use;
                    remaining -= use * value;
                }
            }

            return remaining == 0;
        }

        // Админ: посмотреть баланс монет в автомате
        public int GetCollectedCents() => _collectedCents;

        // Админ: снять собранные средства (обнуляет _collectedCents и возвращает сумму в копейках)
        public int CollectFunds()
        {
            int tmp = _collectedCents;
            _collectedCents = 0;
            return tmp;
        }

        // Админ: напрямую добавить монеты в сток (пополнение для сдачи)
        public void AdminAddCoins(Coin coin, int count)
        {
            _coinStock.Add(coin, count);
        }

        // Админ: получить состояние монет
        public string GetCoinStatus() => _coinStock.ToString();

        // Админ: пополнить запас товара
        public bool AdminRestockProduct(int productId, int addQuantity)
        {
            if (!_products.ContainsKey(productId)) return false;
            _products[productId].Quantity += addQuantity;
            return true;
        }

        public bool AdminAddProduct(int id, string name, int priceCents, int quantity)
        {
            if (_products.ContainsKey(id)) return false;
            _products[id] = new Product(id, name, priceCents, quantity);
            return true;
        }
    }

    class Program
    {
        static void Main(string[] args)
        {
            var vm = new VendingMachine();
            var tx = new Transaction();

            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("=== Вендинговый автомат — Лабораторная работа (ООП, C#) ===\n");

            while (true)
            {
                Console.WriteLine("1. Показать товары\n2. Вставить монету\n3. Выбрать товар\n4. Отменить и вернуть монеты\n5. Режим администратора\n0. Выход");
                Console.Write("Выберите действие: ");
                var key = Console.ReadLine()?.Trim();
                Console.WriteLine();

                if (key == "0") break;

                switch (key)
                {
                    case "1":
                        Console.WriteLine("Доступные товары:");
                        foreach (var p in vm.GetProducts())
                            Console.WriteLine(p.ToString());
                        Console.WriteLine();
                        break;
                    case "2":
                        Console.WriteLine("Доступные номиналы (в копейках):");
                        foreach (Coin c in Enum.GetValues(typeof(Coin)))
                            Console.WriteLine($"{(int)c} — {c}");
                        Console.Write("Введите номинал (в копейках), например 100 для 1₽: ");
                        if (int.TryParse(Console.ReadLine(), out int val))
                        {
                            if (Enum.IsDefined(typeof(Coin), val))
                            {
                                tx.Insert((Coin)val);
                                Console.WriteLine($"Вставлено: {tx.InsertedCents() / 100.0:F2} ₽\n");
                            }
                            else
                                Console.WriteLine("Неподдерживаемый номинал.\n");
                        }
                        else Console.WriteLine("Ошибка ввода.\n");
                        break;
                    case "3":
                        Console.Write("Введите id товара: ");
                        if (int.TryParse(Console.ReadLine(), out int id))
                        {
                            if (vm.TryBuy(id, tx, out var change, out var message))
                            {
                                Console.WriteLine(message);
                                if (change != null && change.Count > 0)
                                {
                                    Console.WriteLine("Сдача:");
                                    foreach (var kv in change)
                                        Console.WriteLine($"{kv.Key} x{kv.Value}");
                                }
                                Console.WriteLine();
                            }
                            else
                            {
                                Console.WriteLine("Не удалось совершить покупку: " + message + "\n");
                            }
                        }
                        else Console.WriteLine("Ошибка ввода.\n");
                        break;
                    case "4":
                        var returned = vm.Cancel(tx);
                        if (returned.Count == 0) Console.WriteLine("Нет вставленных монет.\n");
                        else
                        {
                            Console.WriteLine("Возвращены монеты:");
                            foreach (var kv in returned)
                                if (kv.Value > 0)
                                    Console.WriteLine($"{kv.Key} x{kv.Value}");
                            Console.WriteLine();
                        }
                        break;
                    case "5":
                        AdminMenu(vm);
                        break;
                    default:
                        Console.WriteLine("Неизвестная команда.\n");
                        break;
                }
            }

            Console.WriteLine("Завершение работы. До свидания!");
        }

        static void AdminMenu(VendingMachine vm)
        {
            Console.Write("Введите admin-пароль: ");
            var pass = Console.ReadLine();
            if (pass != "admin")
            {
                Console.WriteLine("Неверный пароль.\n");
                return;
            }

            while (true)
            {
                Console.WriteLine("--- Администратор ---");
                Console.WriteLine("1. Посмотреть товары\n2. Пополнить товар\n3. Добавить новый товар\n4. Посмотреть монеты\n5. Добавить монеты\n6. Снять собранные средства\n0. Выход в пользовательский режим");
                Console.Write("Выберите: ");
                var cmd = Console.ReadLine()?.Trim();
                Console.WriteLine();
                if (cmd == "0") break;

                switch (cmd)
                {
                    case "1":
                        foreach (var p in vm.GetProducts()) Console.WriteLine(p.ToString());
                        Console.WriteLine();
                        break;
                    case "2":
                        Console.Write("ID товара для пополнения: ");
                        if (!int.TryParse(Console.ReadLine(), out int id)) { Console.WriteLine("Ошибка id.\n"); break; }
                        Console.Write("Количество для добавления: ");
                        if (!int.TryParse(Console.ReadLine(), out int addQ)) { Console.WriteLine("Ошибка количества.\n"); break; }
                        if (vm.AdminRestockProduct(id, addQ)) Console.WriteLine("Пополнение выполнено.\n");
                        else Console.WriteLine("Товар не найден.\n");
                        break;
                    case "3":
                        Console.Write("Новый ID: ");
                        if (!int.TryParse(Console.ReadLine(), out int newId)) { Console.WriteLine("Ошибка id.\n"); break; }
                        Console.Write("Название: ");
                        var name = Console.ReadLine();
                        Console.Write("Цена (в рублях, например 1,50): ");
                        var priceStr = Console.ReadLine();
                        if (!double.TryParse(priceStr, out double priceRub)) { Console.WriteLine("Ошибка цены.\n"); break; }
                        Console.Write("Количество: ");
                        if (!int.TryParse(Console.ReadLine(), out int qqq)) { Console.WriteLine("Ошибка количества.\n"); break; }
                        int priceCents = (int)Math.Round(priceRub * 100);
                        if (vm.AdminAddProduct(newId, name, priceCents, qqq)) Console.WriteLine("Товар добавлен.\n");
                        else Console.WriteLine("Товар с таким ID уже существует.\n");
                        break;
                    case "4":
                        Console.WriteLine("Состояние монет: " + vm.GetCoinStatus());
                        Console.WriteLine();
                        break;
                    case "5":
                        Console.WriteLine("Доступные номиналы:");
                        foreach (Coin c in Enum.GetValues(typeof(Coin)))
                            Console.WriteLine($"{(int)c} — {c}");
                        Console.Write("Введите номинал (в копейках): ");
                        if (!int.TryParse(Console.ReadLine(), out int coinVal) || !Enum.IsDefined(typeof(Coin), coinVal)) { Console.WriteLine("Ошибка номинала.\n"); break; }
                        Console.Write("Количество: ");
                        if (!int.TryParse(Console.ReadLine(), out int cnt)) { Console.WriteLine("Ошибка количества.\n"); break; }
                        vm.AdminAddCoins((Coin)coinVal, cnt);
                        Console.WriteLine("Монеты добавлены.\n");
                        break;
                    case "6":
                        int taken = vm.CollectFunds();
                        Console.WriteLine($"Снято: {taken / 100.0:F2} ₽\n");
                        break;
                    default:
                        Console.WriteLine("Неизвестная команда.\n");
                        break;
                }
            }
        }
    }
}
