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

        // 1. Спрашиваем, сколько папок
        Console.Write("Сколько папок создать: ");
        int folderCount = int.Parse(Console.ReadLine());

        // 2. Собираем названия папок
        string[] folders = new string[folderCount];

        for (int i = 0; i < folderCount; i++)
        {
            Console.Write($"Название папки {i + 1}: ");
            folders[i] = Console.ReadLine();
        }

        // 3. Получаем путь к рабочему столу
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

        // 4. Создаём папки
        foreach (var folder in folders)
        {
            Directory.CreateDirectory(Path.Combine(desktop, folder));
        }
        var createdFolders = folders;

        // 5. Берём все файлы с рабочего стола
        var files = Directory.GetFiles(desktop);
        var directories = Directory.GetDirectories(desktop);

        var client = new HttpClient();

        // Сначала двигаем файлы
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

        // Теперь двигаем папки
        foreach (var dir in directories)
        {
            string dirName = Path.GetFileName(dir);

            // Чтобы ты случайно не начал складывать папку внутрь самой себя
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
            catch(Exception ex) {
                Console.WriteLine($"папка не перемещина  {dirName}");
            }
        }

        Console.WriteLine("Уборка закончена. Чудо современной автоматизации.");
    }

    static async Task<string> AskModelWhereToPutFile(HttpClient client, string fileName, string[] folders)
    {
        string systemPrompt =
            $"" +
            $"Your task is to classify the file \"{fileName}\" into one of the target folders.\n" +
            $"Allowed folders: ### {string.Join(" | ", folders)} ###\n" +
            $"Instructions:\n" +
            $"- Select the one folder that best matches the file content or type.\n" +
            $"- Your response must consist ONLY of the folder name.\n" +
            $"- Do not use markdown, quotes, or periods.";

        var request = new
        {
            model = "ministral-3:8b",
            messages = new[]
            {
        new { role = "system", content = systemPrompt },
        new { role = "user", content = fileName }
    },
            stream = false,
            // параметры кладутся сюда:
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

        return parsed?.message?.content?.Trim();
    }
}