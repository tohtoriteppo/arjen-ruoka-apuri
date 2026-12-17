using ArjenRuokaApuri.Api.Models;

namespace ArjenRuokaApuri.Api.Data;

public static class RecipeSeedData
{
    public static IReadOnlyList<Recipe> CreateDefaultRecipes() =>
    [
        new Recipe
        {
            Title = "Kermainen kanapasta",
            Instructions = "Ruskista kanasuikaleet ja silputtu sipuli pannulla. Keitä pasta ja sekoita kastikkeeksi ruokakerman kanssa.",
            PrepMinutes = 20,
            DefaultServings = 4,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "kanasuikaleet", Amount = "300 g" },
                new RecipeIngredient { Name = "pasta", Amount = "300 g" },
                new RecipeIngredient { Name = "ruokakerma", Amount = "2 dl" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" }
            ]
        },
        new Recipe
        {
            Title = "Kana-riisivuoka",
            Instructions = "Sekoita riisi, kanasuikaleet, ruokakerma ja kasvikset uunivuokaan. Paista 200 asteessa noin 35 minuuttia.",
            PrepMinutes = 35,
            DefaultServings = 4,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "kanasuikaleet", Amount = "300 g" },
                new RecipeIngredient { Name = "riisi", Amount = "3 dl" },
                new RecipeIngredient { Name = "ruokakerma", Amount = "2 dl" },
                new RecipeIngredient { Name = "herne-maissi-paprika", Amount = "200 g" }
            ]
        },
        new Recipe
        {
            Title = "Tomaattinen linssikeitto",
            Instructions = "Kuullota sipuli ja valkosipuli kattilassa. Lisää punainen linssi, tomaattimurska ja vesi, keitä 15 minuuttia.",
            PrepMinutes = 25,
            DefaultServings = 4,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "punainen linssi", Amount = "2 dl" },
                new RecipeIngredient { Name = "tomaattimurska", Amount = "400 g" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" },
                new RecipeIngredient { Name = "valkosipuli", Amount = "2 kynttä" }
            ]
        },
        new Recipe
        {
            Title = "Nopea makaronipata",
            Instructions = "Ruskista jauheliha ja sipuli, lisää tomaattimurska, makaroni ja vesi. Hauduta kannen alla 12 minuuttia.",
            PrepMinutes = 20,
            DefaultServings = 4,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "jauheliha", Amount = "400 g" },
                new RecipeIngredient { Name = "makaroni", Amount = "300 g" },
                new RecipeIngredient { Name = "tomaattimurska", Amount = "400 g" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" }
            ]
        },
        new Recipe
        {
            Title = "Perinteinen makaronilaatikko",
            Instructions = "Keitä makaroni, ruskista jauheliha ja kaada vuokaan munamaidon kanssa. Paista 200 asteessa 40 minuuttia.",
            PrepMinutes = 50,
            DefaultServings = 5,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "makaroni", Amount = "400 g" },
                new RecipeIngredient { Name = "jauheliha", Amount = "400 g" },
                new RecipeIngredient { Name = "kananmuna", Amount = "2 kpl" },
                new RecipeIngredient { Name = "maito", Amount = "5 dl" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" }
            ]
        },
        new Recipe
        {
            Title = "Nakkikeitto",
            Instructions = "Kuori ja kuutioi peruna ja porkkana, keitä pehmeiksi. Lisää viipaloidut nakit ja mausta lopuksi.",
            PrepMinutes = 25,
            DefaultServings = 4,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "nakki", Amount = "300 g" },
                new RecipeIngredient { Name = "peruna", Amount = "500 g" },
                new RecipeIngredient { Name = "porkkana", Amount = "2 kpl" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" }
            ]
        },
        new Recipe
        {
            Title = "Tonnikalapasta",
            Instructions = "Keitä pasta. Lämmitä pannulla tonnikala, tomaattimurska ja sipuli ja yhdistä pastaan.",
            PrepMinutes = 15,
            DefaultServings = 3,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "pasta", Amount = "250 g" },
                new RecipeIngredient { Name = "tonnikala", Amount = "150 g" },
                new RecipeIngredient { Name = "tomaattimurska", Amount = "400 g" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" }
            ]
        },
        new Recipe
        {
            Title = "Kasvis-munakas",
            Instructions = "Kuullota paprika ja sipuli pannulla, kaada päälle vatkatut kananmunat ja lisää juusto.",
            PrepMinutes = 15,
            DefaultServings = 2,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "kananmuna", Amount = "4 kpl" },
                new RecipeIngredient { Name = "paprika", Amount = "1 kpl" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" },
                new RecipeIngredient { Name = "juusto", Amount = "60 g" }
            ]
        },
        new Recipe
        {
            Title = "Kikhernecurry",
            Instructions = "Kuullota sipuli ja valkosipuli mausteiden kanssa, lisää kikherne ja kookosmaito ja hauduta 15 minuuttia.",
            PrepMinutes = 25,
            DefaultServings = 4,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "kikherne", Amount = "380 g" },
                new RecipeIngredient { Name = "kookosmaito", Amount = "400 ml" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" },
                new RecipeIngredient { Name = "riisi", Amount = "3 dl" }
            ]
        },
        new Recipe
        {
            Title = "Uunilohi ja perunat",
            Instructions = "Laita lohifilee ja lohkotut perunat uunipellille, sivele ruokakerma lohelle ja paista 200 asteessa 30 minuuttia.",
            PrepMinutes = 35,
            DefaultServings = 4,
            PriceTier = "Keskihintainen",
            Ingredients =
            [
                new RecipeIngredient { Name = "lohi", Amount = "500 g" },
                new RecipeIngredient { Name = "peruna", Amount = "600 g" },
                new RecipeIngredient { Name = "ruokakerma", Amount = "2 dl" },
                new RecipeIngredient { Name = "sitruuna", Amount = "1 kpl" }
            ]
        },
        new Recipe
        {
            Title = "Kaali-jauhelihapata",
            Instructions = "Ruskista jauheliha ja sipuli, lisää suikaloitu kaali ja porkkana ja hauduta pehmeäksi.",
            PrepMinutes = 35,
            DefaultServings = 5,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "kaali", Amount = "600 g" },
                new RecipeIngredient { Name = "jauheliha", Amount = "400 g" },
                new RecipeIngredient { Name = "porkkana", Amount = "2 kpl" },
                new RecipeIngredient { Name = "sipuli", Amount = "1 kpl" }
            ]
        },
        new Recipe
        {
            Title = "Pinaattiletut",
            Instructions = "Sekoita maito, kananmuna, vehnäjauho ja pinaatti tasaiseksi taikinaksi ja paista lettupannulla.",
            PrepMinutes = 25,
            DefaultServings = 3,
            PriceTier = "Edullinen",
            Ingredients =
            [
                new RecipeIngredient { Name = "pinaatti", Amount = "150 g" },
                new RecipeIngredient { Name = "maito", Amount = "5 dl" },
                new RecipeIngredient { Name = "kananmuna", Amount = "2 kpl" },
                new RecipeIngredient { Name = "vehnäjauho", Amount = "2,5 dl" }
            ]
        }
    ];
}
