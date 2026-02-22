using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

class Program
{
    private class ChatResponse
    {
        public Message message { get; set; }
    }

    private class Message
    {
        public string role { get; set; }
        public string content { get; set; }
    }

    static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        //Console.Write("Сколько папок создать: ");
        int folderCount;
        while (true)
        {
            Console.Write("Сколько папок создать: ");
            if (int.TryParse(Console.ReadLine(), out folderCount) && folderCount > 0)
                break;
            Console.WriteLine("Введите целое число больше 0");
        }

        // Собираем названия папок
        string[] folders = new string[folderCount+1];
        folders[0] = "other";
        for (int i = 1; i < folderCount + 1; i++)
        {
            try
            {
                Console.Write($"Название папки {i}: ");
                folders[i] = Console.ReadLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка при вводе названия папки: {ex.Message}");
                return;
            }
        }
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        foreach (var folder in folders)
        {
            Directory.CreateDirectory(Path.Combine(desktop, folder));
        }

        var files = Directory.GetFiles(desktop);
        var directories = Directory.GetDirectories(desktop);

        var client = new HttpClient();

        // двигаем файлы
        foreach (var file in files)
        {
            try
            {
                string fileName = Path.GetFileName(file);

                string chosenFolder = await AskModelWhereToPutFile(client, fileName, folders);

                string destination = Path.Combine(desktop, chosenFolder, fileName);
                Console.WriteLine($"Файл перемещается: {fileName} -> {chosenFolder}");
                File.Move(file, destination);

                Console.WriteLine($"Файл перемещён: {fileName} -> {chosenFolder}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"файл не перемещен");
            }
        }

        // двигаем папки
        foreach (var dir in directories)
        {
            string dirName = Path.GetFileName(dir);

            // Чтобы случайно не начало складывать папку внутрь самой себя
            if (Array.Exists(folders, f => f == dirName))
                continue;
            try
            {
                string chosenFolder = await AskModelWhereToPutFile(client, dirName, folders);

                string destination = Path.Combine(desktop, chosenFolder, dirName);
                Console.WriteLine($"Папка перемещается: {dirName} -> {chosenFolder}");
                Directory.Move(dir, destination);

                Console.WriteLine($"Папка перемещена: {dirName} -> {chosenFolder}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"папка не перемещена  {dirName}");
            }
        }

        Console.WriteLine("Уборка закончена. Чудо современной автоматизации.");
    }

    static async Task<string> AskModelWhereToPutFile(HttpClient client, string fileName, string[] folders)
    {
        int [] grade = new int[folders.Length];
        // Намеренно оцениваем каждую папку отдельным запросом.
        // Единый промпт со списком папок давал предвзятые результаты
        // (модель смещалась к первым/последним вариантам в списке).
        for (int i = 1; i < folders.Length; i++)
        {
            string currentFolder = folders[i];

            string systemPrompt =
                $"Rate how well the file named \"{fileName}\" fits into the folder named \"{currentFolder}\".\n" +
                $"Use a scale from 1 to 10, where 1 means 'does not fit at all' and 10 means 'perfect fit'.\n" +
                $"Instructions:\n" +
                $"- Your response must consist ONLY of a single number between 1 and 10.\n" +
                $"- Do not use any text, markdown, quotes, or periods.";

            var request = new
            {
                model = "ministral-3:8b",
                messages = new[]
                {
        new { role = "system", content = systemPrompt },
        new { role = "user", content = fileName }
    },
                stream = false,
                options = new
                {
                    temperature = 0.0
                }
            };

            var json = JsonSerializer.Serialize(request);

            var response = await client.PostAsync(
                "http://localhost:11434/api/chat",
                new StringContent(json, Encoding.UTF8, "application/json")
            );

            var raw = await response.Content.ReadAsStringAsync();
            var parsed = JsonSerializer.Deserialize<ChatResponse>(raw);
            Console.WriteLine($"Оценка для папки {currentFolder}: {parsed?.message?.content?.Trim()}");

            string raw_grade = parsed?.message?.content?.Trim() ?? "0";
            // Берём только цифры на случай если модель добавила точку или текст
            raw_grade = System.Text.RegularExpressions.Regex.Match(raw_grade, @"\d+").Value;
            int.TryParse(raw_grade, out grade[i]);

        }

        // ишем папку с самой большой оценкой
        int maxIndex = 0;
        int maxGrade = -1;
        bool tie = false;
        for (int i = 0; i < grade.Length; i++)
        {
            if (grade[i] > maxGrade)
            {
                maxGrade = grade[i];
                maxIndex = i;
                tie = false;
            }
            else if (grade[i] == maxGrade)
            {
                tie = true;
            }
        }
        //Console.WriteLine(maxGrade);
        //Console.WriteLine(tie);
        if (tie || maxGrade<5)
        {
            return "other";
        }

        return folders[maxIndex];
    }
}