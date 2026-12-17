using System;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles; //крутая библиотека с безопасными генераторами, лучше чем random

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Раздаёт HTML-страницу и другие файлы из папки wwwroot.
app.UseStaticFiles();

// Открывает генератор по корневому адресу сайта. команда избавляет от необходимости дописывать имя файла в адресную строку вручную.
app.MapGet("/", () => Results.Redirect("/PasswordGenerator.html"));

// Принимает параметры с формы и возвращает созданные пароли в формате JSON.
app.MapPost("/api/passwords", (GeneratePasswordsRequest request) =>
{
    // Проверяем те же пределы, что указаны в полях HTML-формы.
    if (request.Count < 1 || request.Count > 20 ||
        request.Length < 4 || request.Length > 64)
    {
        return Results.BadRequest("Количество должно быть от 1 до 20, длина — от 4 до 64.");
    }

    // В режиме псевдослов настройки цифр и спецсимволов не применяются.
    var passwords = request.UsePseudowords
        ? GeneratorPasswords.GeneratePseudowordsPasswords(
            request.Length,
            request.Count,
            flagCapLet: request.UseUppercase)
        : GeneratorPasswords.GenerateRandomPasswords(
            request.Length,
            request.Count,
            flagDigit: request.UseDigits,
            flagSymbols: request.UseSymbols,
            flagRandSymb: true,
            flagAlphabet: true,
            flagCapLet: request.UseUppercase);

    return Results.Ok(passwords);
});

// Получает пароли из формы и отдаёт браузеру текстовый файл.
app.MapPost("/api/passwords/file", async (HttpRequest request) =>
{
    var form = await request.ReadFormAsync();
    var passwords = form["passwords"].ToString();

    if (string.IsNullOrWhiteSpace(passwords))
    {
        return Results.BadRequest("Сначала сгенерируйте пароли.");
    }

    return Results.File(
        System.Text.Encoding.UTF8.GetBytes(passwords),
        "text/plain",
        "passwords.txt");
});

app.Run();

// Параметры, которые браузер отправляет на /api/passwords.
record GeneratePasswordsRequest(
    int Count,
    int Length,
    bool UseDigits,
    bool UseSymbols,
    bool UseUppercase,
    bool UsePseudowords);

static class GeneratorPasswords
{
    const string Digits = "0123456789";
    const string Alphabet = "abcdefghijklmnopqrstuvwxyz";
    const string Symbols = "~`@#$%^&*()_+-=[]{};'\\:\"|,./<>?";
    const string Vowels = "eeeeeeeeaaaaaaaooooooiiiiiiuuuy";
    const string Consonants = "tttttnnnnnnsssssrrrrrlllllddddcccccmmmmmmppppppbbbbbggggffffhhhhvvvvwwwwyyyykkkjqxz";
    static readonly string[] Syllables = ["CCVC", "CVC", "CV", "CVCC", "VC", "V"];
    static readonly Dictionary<char, string> CombinationsConsonants = new()
    { //содержит частые сочетания букв для подражания языку
        { 'b', "lr" }, { 'c', "hlr" }, { 'd', "rw" },
        { 'f', "lr" }, { 'g', "hlr" }, { 'k', "lnr" },
        { 'p', "hlr" }, { 's', "chklmnptw" }, { 't', "hrw" } 
    };
    
    static readonly Dictionary<char, string> CombinationsVowels = new()
    {
        { 'a', "iu" }, { 'e', "aeiu" }, { 'i', "eo" }, { 'o', "aiou" }, { 'u', "ei" }
    };

    //алгоритм Фишера-Йейтса (иногда называют Кнута) отвечает за случайное тасование символов в строке
    static string ShuffleFisherYatesForStr(string secret)
    {
        int i = 0, j = 0, n = secret.Length;
        if (n == 0) return secret;
        char[] arr = secret.ToCharArray();

        for (i = n - 1; i > 0; i--) // ставим i-ый элемент в случайное место
        {
            j = RandomNumberGenerator.GetInt32(0, i + 1);
            (arr[i], arr[j]) = (arr[j], arr[i]);
        }

        return new string(arr);
    }
    
    static List<string> ShuffleFisherYatesForList(List<string> secret)
    {
        int i = 0, j = 0, n = secret.Count();
        if (n == 0) return secret;
        for (i = n - 1; i > 0; i--) // ставим i-ый элемент в случайное место
        {
            j = RandomNumberGenerator.GetInt32(0, i + 1);
            (secret[i], secret[j]) = (secret[j], secret[i]);
        }

        return secret;
    }

    //удаляет уникальные символы, если стоит флаг для неповторяющихся символов
    static string RemoveUsedChar(bool uniqueOnly, string pool, char usedChar)
    {
        if (!uniqueOnly) return pool;

        // Удаляем символ в обоих регистрах
        pool = pool.Replace(char.ToLower(usedChar).ToString(), "");
        pool = pool.Replace(char.ToUpper(usedChar).ToString(), "");
        return pool;
    }

    //генератор с полностью случайными символами
    internal static string[] GenerateRandomPasswords(int length, int count,
        bool flagDigit = true, bool flagSymbols = true, bool flagRandSymb = true,
        bool flagAlphabet = true, bool flagCapLet = true)
    {
        string[] passwords = new string[count]; //учитываю то, что пользователь сам определяет сколько вариков ему надо
        int random_number;
        for (int i = 0; i < count; i++)
        {
            string temp_password = "";
            string password_range = "";
            if (flagDigit)
            {
                random_number = RandomNumberGenerator.GetInt32(0, Digits.Length);
                temp_password += Digits[random_number];
                password_range += Digits;
                password_range = RemoveUsedChar(flagRandSymb, password_range, Digits[random_number]);
            }

            if (flagAlphabet)
            {
                random_number = RandomNumberGenerator.GetInt32(0, Alphabet.Length);
                temp_password += Alphabet[random_number];
                password_range += Alphabet;
                if (flagCapLet)
                {
                    password_range += Alphabet.ToUpper();
                }

                password_range = RemoveUsedChar(flagRandSymb, password_range, Alphabet[random_number]);
            }

            if (flagSymbols)
            {
                random_number = RandomNumberGenerator.GetInt32(0, Symbols.Length);
                temp_password += Symbols[random_number];
                password_range += Symbols;
                password_range = RemoveUsedChar(flagRandSymb, password_range, Symbols[random_number]);
            }

            while (temp_password.Length < length && password_range.Length > 0)
            {
                random_number = RandomNumberGenerator.GetInt32(0, password_range.Length);
                temp_password += password_range[random_number];
                password_range = RemoveUsedChar(flagRandSymb, password_range, password_range[random_number]);
            }

            temp_password = ShuffleFisherYatesForStr(temp_password);
            passwords[i] = temp_password;
        }

        return passwords;
    }

    static string CreateSampleWord(int probability)
    {
        string sample = "";
        int count_of_syllables = 1;
        while (RandomNumberGenerator.GetInt32(0, 100) < probability && count_of_syllables < 4)
        { //с вероятностью probability% добавляем ещё один слог (count_of_words*10)%100
            count_of_syllables++;
        }
        for (int k = 0; k < count_of_syllables; k++)
        {
            int rand;
            //здесь прописаны правила генерации будущих слов, мне кажется читаемее, если так нет больших слипалок их согласных
            if (sample.EndsWith("CC"))
                rand = RandomNumberGenerator.GetInt32(4, 5);
            else if (sample.EndsWith("C"))
                rand = RandomNumberGenerator.GetInt32(1, 5);
            else if (sample.EndsWith("V"))
                rand = RandomNumberGenerator.GetInt32(0, 4);
            else 
                rand = RandomNumberGenerator.GetInt32(0, 5);
            sample += Syllables[rand];
        }
        return sample;
    }

    static string FillSampleWord(string secret, bool capLetters) //использует только флаг заглавныз букв остальное мне лень прикручивать
    {
        int i = 0, j = 0, n = secret.Length;
        if (n == 0) return secret;
        char[] arr = secret.ToCharArray();

        for (i = 0; i < n; i++)
        {
            int currentIndex = i;
            bool capitalizeCurrent = capLetters && (i == 0 || arr[i - 1] == '-');

            if (arr[i] == 'C' )
            {
                j = RandomNumberGenerator.GetInt32(0, Consonants.Length);
                arr[i] = Consonants[j];

                if (i + 1 < n && arr[i + 1] == 'C') // если следующий согласный
                {
                    if (CombinationsConsonants.TryGetValue(arr[i], out string combinations))
                    { //проверяем на частые сочетания
                        j = RandomNumberGenerator.GetInt32(0, combinations.Length);
                        arr[i + 1] = combinations[j];
                    }
                    else
                    { //ставим гласную
                        j = RandomNumberGenerator.GetInt32(0, Vowels.Length);
                        arr[i + 1] = Vowels[j];
                    }
                    i++; //перешагиваем
                }
            }
            else if (arr[i] == 'V')
            {
                j = RandomNumberGenerator.GetInt32(0, Vowels.Length);
                if(i == 0) j = RandomNumberGenerator.GetInt32(0, Vowels.Length-2);
                arr[i] = Vowels[j];
                //if (i + 1 < n && arr[i + 1] == '-' || i + 1 == n) arr[i] = 'e';
                
                if (i + 1 < n && arr[i + 1] == 'V') //если следующих гласный
                {
                    if (CombinationsVowels.TryGetValue(arr[i], out string combinations))
                    { //проверяем на частые сочетания
                        j = RandomNumberGenerator.GetInt32(0, combinations.Length);
                        arr[i + 1] = combinations[j];
                    }
                    else
                    { //ставим гласную
                        j = RandomNumberGenerator.GetInt32(0, Consonants.Length);
                        arr[i + 1] = Consonants[j];
                    }
                    i++; //перешагиваем
                }
            }

            // Сохраняем индекс до пропуска парных букв, чтобы заглавной стала первая буква слова.
            if (capitalizeCurrent)
            {
                arr[currentIndex] = char.ToUpper(arr[currentIndex]);
            }
        }
        return new string(arr);
    }
    
    //генератор с псевдословами
    internal static string[] GeneratePseudowordsPasswords(int length, int count,
        bool flagCapLet = true)
    {
        string[] passwords = new string[count]; //так же возвращает желаемое для пользователя количество паролей
        Array.Fill(passwords, string.Empty); //ОБЯЗАТЕЛЬНО запоняем нулевыми строками, чтобы ничего не вылетало
        
        for (int i = 0; i < count; i++)
        {
            List<string> samples = new List<string>();
            string sample = "";
            passwords[i] = CreateSampleWord(40);
            samples.Add(passwords[i]);

            while (passwords[i].Length < length)
            {
                int cur_probability = 80 - (100*passwords[i].Length)/length;
                sample = CreateSampleWord(cur_probability > 0 ? cur_probability : 20);
                passwords[i] += "-" + sample;
                samples.Add(sample);
            }
            while (passwords[i].Length > length)
            {
                int lastDashIndex = passwords[i].LastIndexOf('-');
                if (lastDashIndex > 0) //если дефис найден, обрезаем строку до него
                {
                    passwords[i] = passwords[i].Substring(0, lastDashIndex);
                    samples.RemoveAt(samples.Count - 1);
                }
                else
                { //на случай, если первое же слово оказалось длиннее length
                    passwords[i] = passwords[i].Substring(0, length);
                    break;
                } //в данном случае длина пароля неабсолютна и будет меньше заданной длины, если нет прибавки для спецсимволов или цифр
            }

            samples = ShuffleFisherYatesForList(samples);
            passwords[i] = string.Join("-", samples);
            passwords[i] = FillSampleWord(passwords[i], flagCapLet);
            
        }
        return passwords;
    }

}