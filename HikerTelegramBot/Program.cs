using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Microsoft.EntityFrameworkCore; 
using HikerTelegramBot.Models;
using Telegram.Bot.Types.ReplyMarkups;
using System.IO;


string botToken = File.ReadAllText("token.txt").Trim();

using var cts = new CancellationTokenSource();
var botClient = new TelegramBotClient(botToken, cancellationToken: cts.Token);

using (var db = new AppDbContext())
{
    db.Database.Migrate();
    Console.WriteLine("База даних успішно підключена та оновлена!");

    if (db.Products.Any(p => p.Name == "Гречка" || p.Name == "Вівсянка"))
    {
        Console.WriteLine("Знайдено старі продукти. Очищаємо таблицю...");
        db.Products.RemoveRange(db.Products);
        db.SaveChanges();
    }

    
    if (!db.Products.Any())
    {
        Console.WriteLine("База продуктів порожня. Додаємо конструктор меню...");
        db.Products.AddRange(
            new Product { Name = "Ранкова каша", CaloriesPer100g = 350, Proteins = 12, Fats = 5, Carbs = 65, IsSublimate = false },
            new Product { Name = "Солодкий додаток", CaloriesPer100g = 320, Proteins = 5, Fats = 8, Carbs = 60, IsSublimate = false },
            new Product { Name = "Гарнір", CaloriesPer100g = 340, Proteins = 10, Fats = 2, Carbs = 70, IsSublimate = false },
            new Product { Name = "М'ясо/Білок", CaloriesPer100g = 250, Proteins = 18, Fats = 15, Carbs = 0, IsSublimate = false },
            new Product { Name = "Гаряча вечеря", CaloriesPer100g = 400, Proteins = 15, Fats = 10, Carbs = 60, IsSublimate = true },
            new Product { Name = "Швидкий перекус", CaloriesPer100g = 500, Proteins = 10, Fats = 30, Carbs = 50, IsSublimate = false }
        );
        db.SaveChanges();
    }

    var me = await botClient.GetMe();
    Console.WriteLine($"Бот почав працювати: @{me.Username}");

    botClient.OnMessage += OnMessage;

    Console.WriteLine("Натисни Enter, щоб зупинити програму...");
    Console.ReadLine();
    cts.Cancel();

    async Task OnMessage(Message message, UpdateType type)
    {
        try
        {
            if (message.Text is null) return;

            var chatId = message.Chat.Id;
            var text = message.Text;

            using var db = new AppDbContext();
            var hiker = db.Hikers.FirstOrDefault(h => h.TelegramChatId == chatId);

            
            var mainMenuKeyboard = new ReplyKeyboardMarkup(new[]
            {
            new KeyboardButton[] { "🗺 Створити похід", "🎒 Зібрати рюкзак" },
            new KeyboardButton[] { "🗂 Мої походи", "❌ Видалити похід" },
            new KeyboardButton[] { "⚙️ Змінити профіль" }
        })
            { ResizeKeyboard = true };

            var cancelKeyboard = new ReplyKeyboardMarkup(new[]
        {
            new KeyboardButton[] { "Скасувати 🔙" }
        })
            { ResizeKeyboard = true };

            
            if (text == "/start")
            {
                if (hiker == null)
                {
                    
                    hiker = new Hiker
                    {
                        TelegramChatId = chatId,
                        Name = message.Chat.FirstName ?? "Мандрівник",
                        CurrentState = "WaitingForWeight"
                    };
                    db.Hikers.Add(hiker);
                    await db.SaveChangesAsync();

                    await botClient.SendMessage(
                        chatId: chatId,
                        text: $"Привіт, {hiker.Name}! Я твій помічник у плануванні походів. Давай налаштуємо твій профіль.\n\nНапиши свою вагу в кілограмах (наприклад: 80):",
                        replyMarkup: new ReplyKeyboardRemove()
                    );
                }
                
                else if (hiker.CurrentState == "MainMenu")
                {
                    await botClient.SendMessage(
                        chatId: chatId,
                        text: $"З поверненням, {hiker.Name}! Твій профіль уже налаштований. Базова потреба: {hiker.CalculateBMR()} ккал.",
                        replyMarkup: mainMenuKeyboard
                    );
                }
                else
                {
                    
                    hiker.CurrentState = "WaitingForWeight";
                    await db.SaveChangesAsync();
                    await botClient.SendMessage(
                        chatId: chatId,
                        text: "Профіль не було налаштовано до кінця. Напиши свою вагу в кілограмах (наприклад: 80):",
                        replyMarkup: new ReplyKeyboardRemove()
                    );
                }
                return;
            }

            if (hiker == null)
            {
                await botClient.SendMessage(chatId, "Будь ласка, натисніть /start для початку роботи.");
                return;
            }

            if (text == "Скасувати 🔙")
            {
                hiker.CurrentState = "MainMenu";
                await db.SaveChangesAsync();
                await botClient.SendMessage(chatId, "Дію скасовано. Повертаємось у головне меню 🏠", replyMarkup: mainMenuKeyboard);
                return;
            }

            // МАШИНА СТАНІВ
            switch (hiker.CurrentState)
            {
                case "WaitingForWeight":
                    
                    if (double.TryParse(text, out double weight) && weight > 0 && weight <= 200)
                    {
                        hiker.WeightKg = weight;
                        hiker.CurrentState = "WaitingForHeight";
                        await db.SaveChangesAsync();
                        await botClient.SendMessage(chatId, "Тепер введи свій зріст у см (наприклад: 180):");
                    }
                    else
                    {
                        
                        await botClient.SendMessage(chatId, "Будь ласка, введи реальну вагу цифрами.");
                    }
                    break;

                case "WaitingForHeight":
                    
                    if (double.TryParse(text, out double height) && height > 0 && height <= 250)
                    {
                        hiker.HeightCm = height;
                        hiker.CurrentState = "WaitingForAge";
                        await db.SaveChangesAsync();
                        await botClient.SendMessage(chatId, "Введи свій вік (повних років):");
                    }
                    else
                    {
                        await botClient.SendMessage(chatId, "Будь ласка, введи реальний зріст цифрами.");
                    }
                    break;

                case "WaitingForAge":
                    
                    if (int.TryParse(text, out int age) && age > 0 && age <= 100)
                    {
                        hiker.Age = age;
                        hiker.CurrentState = "WaitingForGender";
                        await db.SaveChangesAsync();

                        var genderKeyboard = new ReplyKeyboardMarkup(new[] { new KeyboardButton[] { "Чоловіча", "Жіноча" } }) { ResizeKeyboard = true, OneTimeKeyboard = true };
                        await botClient.SendMessage(chatId, "Обери свою стать:", replyMarkup: genderKeyboard);
                    }
                    else
                    {
                        await botClient.SendMessage(chatId, "Будь ласка, введи реальний вік цифрами.");
                    }
                    break;

                case "WaitingForGender":
                    if (text == "Чоловіча") hiker.Gender = "Male";
                    else if (text == "Жіноча") hiker.Gender = "Female";
                    else
                    {
                        await botClient.SendMessage(chatId, "Використай кнопки для вибору статі.");
                        return;
                    }

                    hiker.CurrentState = "MainMenu";
                    await db.SaveChangesAsync();

                    await botClient.SendMessage(
                        chatId: chatId,
                        text: $"🎉 Профіль успішно збережено!\n\nТвоя базова метаболічна потреба: {hiker.CalculateBMR()} ккал на добу.\n\nОбери дію в меню нижче:",
                        replyMarkup: mainMenuKeyboard
                    );
                    break;

                // ГОЛОВНЕ МЕНЮ
                case "MainMenu":
                    if (text == "🗺 Створити похід")
                    {
                        hiker.CurrentState = "WaitingForDestination";
                        await db.SaveChangesAsync();
                        await botClient.SendMessage(chatId, "Куди ти плануєш піти? (Наприклад: Карпати, Горгани)", replyMarkup: cancelKeyboard);
                    }
                    else if (text == "⚙️ Змінити профіль")
                    {
                        hiker.CurrentState = "WaitingForWeight";
                        await db.SaveChangesAsync();
                        await botClient.SendMessage(chatId, "🔄 Оновлення профілю.\n\nВведи свою нову вагу в кілограмах:", replyMarkup: cancelKeyboard);
                    }
                    else if (text == "🗂 Мої походи")
                    {
                        
                        var routes = db.Routes.Where(r => r.HikerId == hiker.Id).ToList();
                        if (!routes.Any()) { await botClient.SendMessage(chatId, "У тебе ще немає запланованих походів.", replyMarkup: mainMenuKeyboard); }
                        else
                        {
                            string responseText = "📋 **Твої заплановані походи:**\n\n";
                            foreach (var r in routes)
                            {
                                double bmr = hiker.CalculateBMR();
                                double daily = r.CalculateTotalDailyCalories(bmr);
                                responseText += $"🆔 **ID: {r.Id}** | 🏔 {r.Destination}\n⏱ Тривалість: {r.Days} днів ({r.DifficultyLevel})\n🔥 Калорій на день: {Math.Round(daily)} ккал\n🎒 Всього на похід: {Math.Round(daily * r.Days)} ккал\n-------------------------\n";
                            }
                            await botClient.SendMessage(chatId, responseText, parseMode: ParseMode.Markdown, replyMarkup: mainMenuKeyboard);
                        }
                    }
                    else if (text == "❌ Видалити похід")
                    {
                        var routes = db.Routes.Where(r => r.HikerId == hiker.Id).ToList();
                        if (!routes.Any()) { await botClient.SendMessage(chatId, "У тебе немає походів для видалення.", replyMarkup: mainMenuKeyboard); }
                        else
                        {
                            hiker.CurrentState = "WaitingForDelete";
                            await db.SaveChangesAsync();
                            await botClient.SendMessage(chatId, "Введіть 🆔 **ID походу**, який ви хочете видалити:", replyMarkup: cancelKeyboard);
                        }
                    }
                    else if (text == "🎒 Зібрати рюкзак")
                    {
                        var routes = db.Routes.Where(r => r.HikerId == hiker.Id).ToList();
                        if (!routes.Any()) { await botClient.SendMessage(chatId, "У тебе ще немає походів! Спочатку створи маршрут.", replyMarkup: mainMenuKeyboard); }
                        else
                        {
                            hiker.CurrentState = "WaitingForRouteToPack";
                            await db.SaveChangesAsync();
                            await botClient.SendMessage(chatId, "Введи 🆔 **ID походу**, для якого хочеш розрахувати їжу:", parseMode: ParseMode.Markdown, replyMarkup: cancelKeyboard);
                        }
                    }
                    else
                    {
                        await botClient.SendMessage(chatId, "Будь ласка, обери дію з кнопок меню.", replyMarkup: mainMenuKeyboard);
                    }
                    break;

                case "WaitingForDestination":
                    var newRoute = new Route { HikerId = hiker.Id, Destination = text };
                    db.Routes.Add(newRoute);
                    hiker.CurrentState = "WaitingForDays";
                    await db.SaveChangesAsync();
                    await botClient.SendMessage(chatId, "На скільки днів планується похід?");
                    break;

                case "WaitingForDays":
                    
                    if (int.TryParse(text, out int days) && days > 0 && days <= 14)
                    {
                        var currentRoute = db.Routes.Where(r => r.HikerId == hiker.Id).OrderByDescending(r => r.Id).FirstOrDefault();
                        if (currentRoute != null)
                        {
                            currentRoute.Days = days;
                            hiker.CurrentState = "WaitingForDifficulty";
                            await db.SaveChangesAsync();

                            var diffKeyboard = new ReplyKeyboardMarkup(new[] {
                            new KeyboardButton[] { "Легкий (Easy)", "Середній (Medium)", "Складний (Hard)" },
                            new KeyboardButton[] { "Скасувати 🔙" }
                        })
                            { ResizeKeyboard = true, OneTimeKeyboard = true };

                            string diffHelpText = "🏔 **Обери рівень складності походу:**\n\n" +
                                                  "🟢 **Легкий (Easy)** — рівнинна місцевість, хороші стежки, без значних перепадів висот. Підходить для новачків.\n\n" +
                                                  "🟡 **Середній (Medium)** — низькогор'я або пересічена місцевість, лісові підйоми, помірна вага рюкзака.\n\n" +
                                                  "🔴 **Складний (Hard)** — стрімкі гори (наприклад, затяжні підйоми на хребти), значний набір висоти, важкий рюкзак або складні погодні умови.";

                            await botClient.SendMessage(chatId, diffHelpText, parseMode: ParseMode.Markdown, replyMarkup: diffKeyboard);
                        }
                    }
                    else
                    {
                        
                        await botClient.SendMessage(chatId, "Будь ласка, введи коректну кількість днів цифрою.");
                    }
                    break;

                case "WaitingForDifficulty":
                    var routeDiff = db.Routes.Where(r => r.HikerId == hiker.Id).OrderByDescending(r => r.Id).FirstOrDefault();
                    if (routeDiff != null)
                    {
                        if (text.Contains("Easy")) routeDiff.DifficultyLevel = "Easy";
                        else if (text.Contains("Medium")) routeDiff.DifficultyLevel = "Medium";
                        else if (text.Contains("Hard")) routeDiff.DifficultyLevel = "Hard";
                        else { await botClient.SendMessage(chatId, "Використай кнопки."); return; }

                        hiker.CurrentState = "MainMenu";
                        await db.SaveChangesAsync(); 

                        double bmr = hiker.CalculateBMR();
                        double dailyCals = routeDiff.CalculateTotalDailyCalories(bmr);

                        
                        await botClient.SendMessage(chatId,
                            $"✅ Маршрут '{routeDiff.Destination}' успішно збережено в базі даних!\n\n" +
                            $"🆔 **ID цього походу: {routeDiff.Id}** *(використовуй його для розрахунку їжі)*\n" +
                            $"🎒 На один день потрібно: {Math.Round(dailyCals)} ккал.",
                            parseMode: ParseMode.Markdown);

                        await botClient.SendMessage(chatId, "Обери наступну дію:", replyMarkup: mainMenuKeyboard);
                    }
                    break;

                case "WaitingForDelete":
                    if (int.TryParse(text, out int routeId))
                    {
                        var routeToDelete = db.Routes.FirstOrDefault(r => r.Id == routeId && r.HikerId == hiker.Id);
                        if (routeToDelete != null)
                        {
                            db.Routes.Remove(routeToDelete);
                            hiker.CurrentState = "MainMenu";
                            await db.SaveChangesAsync();

                            await botClient.SendMessage(chatId, $"❌ Похід '{routeToDelete.Destination}' успішно видалено.", replyMarkup: mainMenuKeyboard);
                        }
                        else await botClient.SendMessage(chatId, "Похід з таким ID не знайдено. Спробуй ще раз:");
                    }
                    else await botClient.SendMessage(chatId, "Введи числовий ID.");
                    break;

                case "WaitingForRouteToPack":
                    if (int.TryParse(text, out int packRouteId))
                    {
                        var routeToPack = db.Routes.FirstOrDefault(r => r.Id == packRouteId && r.HikerId == hiker.Id);
                        if (routeToPack != null)
                        {
                            var products = db.Products.ToList();
                            double bmr = hiker.CalculateBMR();
                            double dailyCals = routeToPack.CalculateTotalDailyCalories(bmr);
                            double totalTripCals = dailyCals * routeToPack.Days;

                            var morningBase = products.First(p => p.Name == "Ранкова каша");
                            var sweetAddon = products.First(p => p.Name == "Солодкий додаток");
                            var lunchBase = products.First(p => p.Name == "Гарнір");
                            var meatItem = products.First(p => p.Name == "М'ясо/Білок");
                            var dinnerItem = products.First(p => p.Name == "Гаряча вечеря");
                            var snackItem = products.First(p => p.Name == "Швидкий перекус");

                            
                            double morningGrams = ((totalTripCals * 0.20) / morningBase.CaloriesPer100g) * 100;
                            double sweetGrams = ((totalTripCals * 0.10) / sweetAddon.CaloriesPer100g) * 100;
                            double lunchGrams = ((totalTripCals * 0.25) / lunchBase.CaloriesPer100g) * 100;
                            double meatGrams = ((totalTripCals * 0.20) / meatItem.CaloriesPer100g) * 100;
                            double dinnerGrams = ((totalTripCals * 0.15) / dinnerItem.CaloriesPer100g) * 100;
                            double snackGrams = ((totalTripCals * 0.10) / snackItem.CaloriesPer100g) * 100;

                            double totalWeightKg = (morningGrams + sweetGrams + lunchGrams + meatGrams + dinnerGrams + snackGrams) / 1000.0;

                            
                            int d = routeToPack.Days;
                            double dailyWeightKg = totalWeightKg / d;

                            string receipt = $"🎒 **Розкладка для '{routeToPack.Destination}' на {d} днів**\n" +
                                             $"🔥 Калорійність: {Math.Round(totalTripCals)} ккал (по {Math.Round(dailyCals)} ккал/день)\n\n" +
                                             $"🥣 **Сніданок:**\n" +
                                             $"- Вуглеводна основа *(Вівсянка, Кускус, Мюслі)*: **{Math.Round(morningGrams)} г** (по {Math.Round(morningGrams / d)} г/день)\n" +
                                             $"- Додаток *(Згущонка, Джем, Сухофрукти)*: **{Math.Round(sweetGrams)} г** (по {Math.Round(sweetGrams / d)} г/день)\n\n" +
                                             $"🍲 **Обід:**\n" +
                                             $"- Крупа *(Гречка, Рис, Перловка, Макарони)*: **{Math.Round(lunchGrams)} г** (по {Math.Round(lunchGrams / d)} г/день)\n" +
                                             $"- Білок *(Тушонка, Сушене м'ясо, Консерви)*: **{Math.Round(meatGrams)} г** (по {Math.Round(meatGrams / d)} г/день)\n\n" +
                                             $"🥘 **Вечеря:**\n" +
                                             $"- Швидка страва *(Сублімований борщ, Супи)*: **{Math.Round(dinnerGrams)} г** (по {Math.Round(dinnerGrams / d)} г/день)\n\n" +
                                             $"🍫 **Перекуси на ходу:**\n" +
                                             $"- Енергія *(Снікерс, Батончики, Горіхи)*: **{Math.Round(snackGrams)} г** (по {Math.Round(snackGrams / d)} г/день)\n\n" +
                                             $"⚖️ **Вага їжі:** {Math.Round(totalWeightKg, 2)} кг (по {Math.Round(dailyWeightKg, 2)} кг/день)";

                            hiker.CurrentState = "MainMenu";
                            await db.SaveChangesAsync();
                            await botClient.SendMessage(chatId, receipt, parseMode: ParseMode.Markdown, replyMarkup: mainMenuKeyboard);
                        }
                        else
                        {
                            await botClient.SendMessage(chatId, "Похід з таким ID не знайдено.", replyMarkup: mainMenuKeyboard);
                            hiker.CurrentState = "MainMenu";
                            await db.SaveChangesAsync();
                        }
                    }
                    else await botClient.SendMessage(chatId, "Введи числовий ID.");
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"СТАЛАСЯ ПОМИЛКА: {ex.Message}");
            Console.ResetColor();
        }
    }
}