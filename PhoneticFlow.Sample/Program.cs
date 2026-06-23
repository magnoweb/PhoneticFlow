using PhoneticFlow;

Console.OutputEncoding = System.Text.Encoding.UTF8;

var samples = new (Language Lang, string Text)[]
{
    (Language.English, "Hello world. This is a simple example of phonetic English spelling."),
    (Language.Spanish, "Hola mundo. El queso y la cerveza son deliciosos."),
    (Language.Portuguese, "Olá mundo. O churrasco e a caipirinha são deliciosos."),
    (Language.French, "Bonjour le monde. Le château est magnifique au bord de l'eau."),
};

foreach ((Language lang, string text) in samples)
{
    var converter = new PhoneticConverter(PhoneticEngineFactory.Create(lang));
    Console.WriteLine($"[{lang}]");
    Console.WriteLine($"  Original:  {text}");
    Console.WriteLine($"  Fonético:  {converter.Convert(text)}");
    Console.WriteLine();
}