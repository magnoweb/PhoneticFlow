using PhoneticFlow;

var converter = new PhoneticConverter();

string[] samples =
[
    "They lived on a remote farm in the west of England.",
    "But nobody thought that Jack Hannaford was stupid.",
    "In those days, there also lived an old soldier called Jack Hannaford.",
];

foreach (string sample in samples)
{
    Console.WriteLine($"Original:  {sample}");
    Console.WriteLine($"Converted: {converter.ConvertParagraph(sample)}");
    Console.WriteLine();
}