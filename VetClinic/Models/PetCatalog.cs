namespace VetClinic.Models;

public static class PetCatalog
{
    public static readonly IReadOnlyDictionary<string, string[]> SpeciesBreeds =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Kedi"] =
            [
                "Tekir",
                "Sarman",
                "Van Kedisi",
                "Ankara Kedisi",
                "British Shorthair",
                "Scottish Fold",
                "İran Kedisi",
                "Siyam",
                "Maine Coon",
                "Diğer"
            ],
            ["Köpek"] =
            [
                "Golden Retriever",
                "Labrador Retriever",
                "Alman Çoban Köpeği",
                "Kangal",
                "Poodle",
                "French Bulldog",
                "Beagle",
                "Husky",
                "Terrier",
                "Melez",
                "Diğer"
            ],
            ["Kuş"] =
            [
                "Muhabbet Kuşu",
                "Sultan Papağanı",
                "Jako Papağan",
                "Kanarya",
                "Cennet Papağanı",
                "Diğer"
            ],
            ["Kemirgen"] =
            [
                "Tavşan",
                "Hamster",
                "Guinea Pig",
                "Çinçilla",
                "Diğer"
            ],
            ["Sürüngen"] =
            [
                "Su Kaplumbağası",
                "Kara Kaplumbağası",
                "İguana",
                "Sakallı Ejder",
                "Diğer"
            ],
            ["Egzotik"] =
            [
                "Gelincik",
                "Kirpi",
                "Papağan (Egzotik)",
                "Diğer"
            ]
        };

    public static IReadOnlyList<string> AllSpecies => SpeciesBreeds.Keys.ToList();

    public static IReadOnlyList<string> AllGenders => ["Dişi", "Erkek", "Bilinmiyor"];

    public static string GetDayNameTr(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        DayOfWeek.Sunday => "Pazar",
        _ => day.ToString()
    };
}
