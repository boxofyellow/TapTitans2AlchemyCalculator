// Parse optional command line arguments: the targeted reward and --timeout (e.g. 90s, 5m, 1h; a bare number is seconds)
var targetedReward = "Wildcards";
var searchTimeout = TimeSpan.FromMinutes(5);
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--timeout")
    {
        if (i + 1 >= args.Length || !tryParseTimeout(args[i + 1], out searchTimeout))
        {
            Console.WriteLine("Invalid --timeout value, expected something like 90s, 5m or 1h");
            Environment.Exit(1);
        }
        i++;
    }
    else
    {
        targetedReward = args[i];
    }
}

static bool tryParseTimeout(string value, out TimeSpan timeout)
{
    timeout = TimeSpan.Zero;
    var multiplier = 1.0;
    if (value.EndsWith('h'))
    {
        multiplier = 3600;
    }
    else if (value.EndsWith('m'))
    {
        multiplier = 60;
    }
    if (multiplier != 1.0 || value.EndsWith('s'))
    {
        value = value[..^1];
    }
    if (!double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var amount) || amount <= 0)
    {
        return false;
    }
    timeout = TimeSpan.FromSeconds(amount * multiplier);
    return true;
}

string[] recipeData = File.ReadAllLines("recipeData.csv");

// Start hidden section for recipe data loading
Console.WriteLine("<details>");
Console.WriteLine("<summary>📁 Recipe Data Loading</summary>");
Console.WriteLine();
Console.WriteLine($"Loaded {recipeData.Length} lines from recipeData.csv");

var ingredients = new List<string>();
var recipes = new Dictionary<(string Ingredient1, string Ingredient2), (int Quantity, string Result)>();
var creationRecipes = new Dictionary<string, (string Ingredient1, string Ingredient2)>();

foreach (var line in recipeData)
{
    Console.WriteLine(line);
    if (line.StartsWith("//"))
    {
        continue;
    }

    var pieces = line.Split(',');
    if (ingredients.Count == 0)
    {
        Console.WriteLine("Ingredients headers:");
        foreach (var piece in pieces)
        {
            if (piece == "X")
            {
                Console.WriteLine("Skipping first header");
                continue;
            }
            Console.WriteLine(piece);

            if (ingredients.Contains(piece))
            {
                Console.WriteLine($"Ingredient {piece} already exists in the set!");
                Environment.Exit(1);
            }
            ingredients.Add(piece);
        }
        continue;
    }

    if (pieces.Length != (ingredients.Count + 1))
    {
        Console.WriteLine($"Row length {pieces.Length} does not match ingredients count {ingredients.Count}!");
        Environment.Exit(1);
    }

    var ingredient1 = pieces[0];
    Console.WriteLine($"Processing ingredient: {ingredient1}");
    if (!ingredients.Contains(ingredient1))
    {
        Console.WriteLine($"Ingredient {ingredient1} not found in the set!");
        Environment.Exit(1);
    }

    for (int i = 1; i < pieces.Length; i++)
    {
        var ingredient2 = ingredients[i - 1];
        if (recipes.ContainsKey((Ingredient1: ingredient1, Ingredient2: ingredient2)))
        {
            Console.WriteLine($"Recipe for ({ingredient1}, {ingredient2}) already exists!");
            Environment.Exit(1);
        }

        var resultText = pieces[i];

        var resultPieces = resultText.Split(' ', 2);

        int quantity = 1;
        var result = resultText;
        if (resultPieces.Length > 1)
        {
            if (int.TryParse(resultPieces[0], out var parsedQuantity) && parsedQuantity > 0)
            {
                quantity = parsedQuantity;
                result = resultPieces[1];
            }
        }

        Console.WriteLine($"Adding recipe: ({ingredient1}, {ingredient2}) => [{quantity}] x {result}");
        recipes[(Ingredient1: ingredient1, Ingredient2: ingredient2)] = (Quantity: quantity, Result: result);

        if (ingredients.Contains(result))
        {
            if (creationRecipes.TryGetValue(result, out var existingIngredients))
            {
                if (existingIngredients.Ingredient1 != ingredient2 || existingIngredients.Ingredient2 != ingredient1)
                {
                    Console.WriteLine($"Conflict: Ingredient {result} can be created by both ({existingIngredients.Ingredient1}, {existingIngredients.Ingredient2}) and ({ingredient1}, {ingredient2})");
                    Environment.Exit(1);
                }
            }

            Console.WriteLine($"Adding creation recipe for {result}: ({ingredient1}, {ingredient2})");
            creationRecipes[result] = (Ingredient1: ingredient1, Ingredient2: ingredient2);
        }
    }
}

// End recipe data loading section
Console.WriteLine();
Console.WriteLine("</details>");

string[] inventoryData = File.ReadAllLines("inventoryData.csv");

// Start hidden section for inventory data loading
Console.WriteLine("<details>");
Console.WriteLine("<summary>📦 Inventory Data Loading</summary>");
Console.WriteLine();
Console.WriteLine($"Loaded {inventoryData.Length} lines from inventoryData.csv");

var inventory = new Dictionary<string, int>();
var first = true;

foreach (var line in inventoryData)
{
    Console.WriteLine(line);
    if (first)
    {
        if (line != "Ingredient,Quantity")
        {
            Console.WriteLine("Invalid inventory header!");
            Environment.Exit(1);
        }
        first = false;
        continue;
    }

    var pieces = line.Split(',');
    if (pieces.Length != 2)
    {
        Console.WriteLine($"Invalid inventory line: {line}");
        Environment.Exit(1);
    }
    var ingredient = pieces[0];
    if (!int.TryParse(pieces[1], out var quantity) || quantity < 0)
    {
        Console.WriteLine($"Invalid quantity for ingredient {ingredient}: {pieces[1]}");
        Environment.Exit(1);
    }

    if (!ingredients.Contains(ingredient))
    {
        Console.WriteLine($"Ingredient {ingredient} not found in ingredients set!");
        Environment.Exit(1);
    }

    if (inventory.ContainsKey(ingredient))
    {
        Console.WriteLine($"Ingredient {ingredient} already exists in inventory!");
        Environment.Exit(1);
    }

    Console.WriteLine($"Adding to inventory: {ingredient} => {quantity}");
    inventory[ingredient] = quantity;
}

// End inventory data loading section
Console.WriteLine();
Console.WriteLine("</details>");

foreach (var ingredient in ingredients)
{
    if (!inventory.ContainsKey(ingredient))
    {
        inventory[ingredient] = 0;
    }
}

var ingredientCost = new Dictionary<string, Dictionary<string, int>>();

// Start hidden section for recipe analysis
Console.WriteLine("<details>");
Console.WriteLine("<summary>📈 Recipe Analysis</summary>");
Console.WriteLine();

foreach (var ingredient in creationRecipes.Keys)
{
    var cost = computeCreateCost(ingredient);
    Console.WriteLine($"Cost to create {ingredient}: {string.Join(", ", cost.Select(c => $"{c.Value} x {c.Key}"))}");
}

Dictionary<string, int> computeCreateCost(string ingredient)
{
    if (ingredientCost.TryGetValue(ingredient, out var cachedCost))
    {
        return cachedCost;
    }

    var result = new Dictionary<string, int>();
    if (creationRecipes.TryGetValue(ingredient, out var existingIngredients))
    {
        result = new(computeCreateCost(existingIngredients.Ingredient1));
        combineCosts(result, computeCreateCost(existingIngredients.Ingredient2));
    }
    else
    {
        result = new() { [ingredient] = 1 };
    }
    ingredientCost[ingredient] = result;
    return result;
}

void combineCosts(Dictionary<string, int> target, Dictionary<string, int> addition)
{
    foreach (var (ingredient, quantity) in addition)
    {
        var existing = target.GetValueOrDefault(ingredient, 0);
        target[ingredient] = existing + quantity;
    }
}

var rewardCosts = new Dictionary<string, List<(string Ingredient1, string Ingredient2, int Quantity, Dictionary<string, int> Cost)>>();

for (int i = 0; i < ingredients.Count; i++)
{
    for (int j = i; j < ingredients.Count; j++)
    {
        var ingredient1 = ingredients[i];
        var ingredient2 = ingredients[j];
        (var quantity, var result) = recipes[(ingredient1, ingredient2)];

        var cost = new Dictionary<string, int>(ingredientCost[ingredient1]);
        combineCosts(cost, ingredientCost[ingredient2]);

        if (!rewardCosts.TryGetValue(result, out var existingCosts))
        {
            existingCosts = [];
            rewardCosts[result] = existingCosts;
        }
        existingCosts.Add((Ingredient1: ingredient1, Ingredient2: ingredient2, Quantity: quantity, Cost: cost));
    }
}

foreach (var reward in rewardCosts.Keys.OrderBy(x => x))
{
    Console.WriteLine($"Possible ways to get reward {reward}:");
    foreach (var (ingredient1, ingredient2, quantity, cost) in rewardCosts[reward].OrderByDescending(x => x.Quantity))
    {
        Console.WriteLine($"  From ({ingredient1}, {ingredient2}) x {quantity} with cost: {string.Join(", ", cost.Select(c => $"{c.Value} x {c.Key}"))} [{((double)quantity)/(double)cost.Sum(c => c.Value)}]");
    }
}

// End recipe analysis section
Console.WriteLine();
Console.WriteLine("</details>");

// Maximize crafting the target reward
Console.WriteLine();
Console.WriteLine($"## 🎯 OPTIMIZING FOR TARGET REWARD: {targetedReward}");
Console.WriteLine();

if (!rewardCosts.ContainsKey(targetedReward))
{
    Console.WriteLine($"Target reward '{targetedReward}' not found in recipes!");
    Environment.Exit(1);
}

// Get all recipes for the target reward, ordered by efficiency (quantity per base ingredient)
var targetRecipes = rewardCosts[targetedReward]
    .OrderByDescending(r => (double)r.Quantity / r.Cost.Sum(c => c.Value))
    .ToList();

// Create a working copy of inventory
var workingInventory = new Dictionary<string, int>(inventory);

// Track total rewards obtained and crafting steps
var totalRewards = 0;
var craftingPlan = new List<(string Action, string Ingredient1, string Ingredient2, int Quantity, string Details)>();

// Every created ingredient costs strictly more base ingredients than either of its components, so ordering by
// descending base cost guarantees an ingredient is processed before the ingredients used to create it.
var expansionOrder = ingredients.OrderByDescending(i => computeCreateCost(i).Sum(c => c.Value)).ToList();

// Determines whether the combined ingredient demand can be satisfied by the inventory, creating intermediate
// ingredients as needed. Since each ingredient has a single creation recipe, it is always best to use an ingredient
// already in the inventory before creating more of it, which makes this check exact and independent of crafting order.
// Returns how much of each ingredient is left over afterwards, or null if the demand can't be satisfied.
Dictionary<string, int>? computeRemaining(Dictionary<string, int> demand)
{
    var needed = new Dictionary<string, int>(demand);
    var remaining = new Dictionary<string, int>(inventory);
    foreach (var ingredient in expansionOrder)
    {
        var deficit = needed.GetValueOrDefault(ingredient, 0) - inventory[ingredient];
        if (deficit > 0)
        {
            if (!creationRecipes.TryGetValue(ingredient, out var recipe))
            {
                return null;
            }

            remaining[ingredient] += deficit;
            needed[recipe.Ingredient1] = needed.GetValueOrDefault(recipe.Ingredient1, 0) + deficit;
            needed[recipe.Ingredient2] = needed.GetValueOrDefault(recipe.Ingredient2, 0) + deficit;
        }
        remaining[ingredient] -= needed.GetValueOrDefault(ingredient, 0);
    }
    return remaining;
}

var craftableIngredients = ingredients.Where(i => creationRecipes.ContainsKey(i)).ToList();

// Upper bound on the reward obtainable from recipes at index >= startIndex using the remaining inventory.
// This is the linear programming relaxation (fractional crafts allowed) solved with the simplex method. It has a
// variable for each target recipe and for each craftable ingredient (how many more to create), and a constraint for
// each ingredient: what gets consumed can't exceed what remains plus what gets created. Unlike reducing everything to
// base ingredients, this respects that ingredients already in the inventory can't be broken back down.
double rewardUpperBound(int startIndex, Dictionary<string, int> remaining)
{
    var rows = ingredients.Count;
    var recipeColumns = targetRecipes.Count - startIndex;
    if (recipeColumns <= 0)
    {
        return 0;
    }
    var columns = recipeColumns + craftableIngredients.Count;

    // Tableau with one row per ingredient and a slack variable for each, plus the objective row
    var width = columns + rows + 1;
    var tableau = new double[rows + 1, width];
    var basis = new int[rows];
    var rowIndex = new Dictionary<string, int>();
    for (int r = 0; r < rows; r++)
    {
        rowIndex[ingredients[r]] = r;
        tableau[r, columns + r] = 1;
        tableau[r, width - 1] = remaining[ingredients[r]];
        basis[r] = columns + r;
    }
    for (int c = 0; c < recipeColumns; c++)
    {
        var (ing1, ing2, quantity, _) = targetRecipes[startIndex + c];
        tableau[rowIndex[ing1], c] += 1;
        tableau[rowIndex[ing2], c] += 1;
        tableau[rows, c] = -quantity;
    }
    for (int c = 0; c < craftableIngredients.Count; c++)
    {
        var created = craftableIngredients[c];
        var (ing1, ing2) = creationRecipes[created];
        tableau[rowIndex[ing1], recipeColumns + c] += 1;
        tableau[rowIndex[ing2], recipeColumns + c] += 1;
        tableau[rowIndex[created], recipeColumns + c] -= 1;
    }

    while (true)
    {
        // Bland's rule (lowest index) avoids cycling
        var pivotColumn = -1;
        for (int c = 0; c < width - 1; c++)
        {
            if (tableau[rows, c] < -1e-9)
            {
                pivotColumn = c;
                break;
            }
        }
        if (pivotColumn < 0)
        {
            return tableau[rows, width - 1];
        }

        var pivotRow = -1;
        var bestRatio = double.PositiveInfinity;
        for (int r = 0; r < rows; r++)
        {
            if (tableau[r, pivotColumn] > 1e-9)
            {
                var ratio = tableau[r, width - 1] / tableau[r, pivotColumn];
                if (ratio < bestRatio - 1e-12 || (Math.Abs(ratio - bestRatio) <= 1e-12 && basis[r] < basis[pivotRow]))
                {
                    bestRatio = ratio;
                    pivotRow = r;
                }
            }
        }
        if (pivotRow < 0)
        {
            // Unbounded, can't happen since every recipe consumes base ingredients
            return double.PositiveInfinity;
        }

        var pivot = tableau[pivotRow, pivotColumn];
        for (int c = 0; c < width; c++)
        {
            tableau[pivotRow, c] /= pivot;
        }
        for (int r = 0; r <= rows; r++)
        {
            if (r == pivotRow || tableau[r, pivotColumn] == 0)
            {
                continue;
            }
            var factor = tableau[r, pivotColumn];
            for (int c = 0; c < width; c++)
            {
                tableau[r, c] -= factor * tableau[pivotRow, c];
            }
        }
        basis[pivotRow] = pivotColumn;
    }
}

// Start hidden section for the search
Console.WriteLine("<details>");
Console.WriteLine("<summary>🔍 SEARCH: Finding the best combination of recipes</summary>");
Console.WriteLine();

// Branch and bound search that decides, recipe by recipe, how many times to craft it (trying the largest count first).
// Ties on reward are broken by consuming the fewest base ingredients among the combinations visited, but branches that
// can at best tie the current reward are not explored.
var bestTotal = 0;
var bestUsed = 0;
var bestCounts = new int[targetRecipes.Count];
var currentCounts = new int[targetRecipes.Count];
var demand = new Dictionary<string, int>();
long nodesExplored = 0;
var searchStopwatch = System.Diagnostics.Stopwatch.StartNew();
var searchTruncated = false;

// Rewards from recipes at index >= k always add up to a multiple of suffixGcd[k], so bounds can be rounded down to one
var suffixGcd = new int[targetRecipes.Count + 1];
for (int i = targetRecipes.Count - 1; i >= 0; i--)
{
    suffixGcd[i] = (int)System.Numerics.BigInteger.GreatestCommonDivisor(suffixGcd[i + 1], targetRecipes[i].Quantity);
}

void search(int k, int total, int used, Dictionary<string, int> remaining)
{
    nodesExplored++;
    if (total > bestTotal || (total == bestTotal && used < bestUsed))
    {
        bestTotal = total;
        bestUsed = used;
        Array.Copy(currentCounts, bestCounts, currentCounts.Length);
    }
    if (k >= targetRecipes.Count)
    {
        return;
    }
    if (searchTruncated || searchStopwatch.Elapsed > searchTimeout)
    {
        // Out of time, keep the best combination found so far
        searchTruncated = true;
        return;
    }

    var extra = (int)Math.Floor(rewardUpperBound(k, remaining) + 1e-6);
    extra -= extra % suffixGcd[k];
    if (total + extra <= bestTotal)
    {
        return;
    }

    // Find every count of this recipe that can be crafted on top of the current combination
    var (ing1, ing2, quantity, cost) = targetRecipes[k];
    var costUsed = cost.Sum(c => c.Value);
    var remainingByCount = new List<Dictionary<string, int>> { remaining };
    while (true)
    {
        demand[ing1] = demand.GetValueOrDefault(ing1, 0) + 1;
        demand[ing2] = demand.GetValueOrDefault(ing2, 0) + 1;
        var next = computeRemaining(demand);
        if (next == null)
        {
            demand[ing1]--;
            demand[ing2]--;
            break;
        }
        remainingByCount.Add(next);
    }

    for (int count = remainingByCount.Count - 1; count >= 0; count--)
    {
        currentCounts[k] = count;
        search(k + 1, total + count * quantity, used + count * costUsed, remainingByCount[count]);
        if (count > 0)
        {
            demand[ing1]--;
            demand[ing2]--;
        }
    }
    currentCounts[k] = 0;
}

search(0, 0, 0, new Dictionary<string, int>(inventory));

Console.WriteLine($"Explored {nodesExplored} combinations in {searchStopwatch.Elapsed.TotalSeconds:F1}s");
if (searchTruncated)
{
    Console.WriteLine($"⚠️ Search stopped after reaching the {searchTimeout} timeout, the result may not be optimal");
}
Console.WriteLine($"Best combination yields {bestTotal} x {targetedReward}");

// Turn the chosen recipes into concrete crafting steps
for (int k = 0; k < targetRecipes.Count; k++)
{
    var (ing1, ing2, quantity, _) = targetRecipes[k];
    for (int n = 0; n < bestCounts[k]; n++)
    {
        var steps = new List<(string Action, string Ingredient1, string Ingredient2, string Result)>();
        if (!tryCraftIngredient(ing1, workingInventory, steps) || !tryCraftIngredient(ing2, workingInventory, steps))
        {
            Console.WriteLine($"Failed to craft ({ing1}, {ing2}) from the chosen combination!");
            Environment.Exit(1);
        }

        foreach (var (action, i1, i2, result) in steps)
        {
            craftingPlan.Add((Action: action, Ingredient1: i1, Ingredient2: i2, Quantity: 1, Details: $"Creating {result}"));
        }

        craftingPlan.Add((Action: "CRAFT", Ingredient1: ing1, Ingredient2: ing2, Quantity: quantity, Details: $"Yielding {quantity} x {targetedReward}"));
        totalRewards += quantity;

        Console.WriteLine($"Crafted ({ing1}, {ing2}) => {quantity} x {targetedReward}");
        if (steps.Count > 0)
        {
            Console.WriteLine($"  Required creating: {string.Join(", ", steps.Select(s => s.Result))}");
        }
    }
}

// Helper function to craft an ingredient (recursively if needed)
bool tryCraftIngredient(string ingredient, Dictionary<string, int> currentInventory, List<(string Action, string Ingredient1, string Ingredient2, string Result)> steps)
{
    if (currentInventory.GetValueOrDefault(ingredient, 0) > 0)
    {
        currentInventory[ingredient]--;
        return true;
    }

    if (!creationRecipes.TryGetValue(ingredient, out var recipe))
    {
        return false;
    }

    var (ing1, ing2) = recipe;

    if (tryCraftIngredient(ing1, currentInventory, steps) && tryCraftIngredient(ing2, currentInventory, steps))
    {
        steps.Add((Action: "CREATE", Ingredient1: ing1, Ingredient2: ing2, Result: ingredient));
        return true;
    }

    return false;
}

// End search section
Console.WriteLine();
Console.WriteLine("</details>");

if (searchTruncated)
{
    Console.WriteLine();
    Console.WriteLine($"> ⚠️ **Search truncated:** the search stopped after reaching the {searchTimeout} timeout. This is the best plan found so far, but a better one may exist.");
    Console.WriteLine();
}

// Start hidden section for Optimization Complete
Console.WriteLine("<details>");
Console.WriteLine("<summary>✅ OPTIMIZATION COMPLETE</summary>");
Console.WriteLine();
Console.WriteLine($"**Total {targetedReward} obtained: {totalRewards}**");
Console.WriteLine();
Console.WriteLine($"Remaining inventory: {string.Join(", ", workingInventory.Where(kv => kv.Value > 0).Select(kv => $"{kv.Value} x {kv.Key}"))}");

// End Optimization Complete section
Console.WriteLine();
Console.WriteLine("</details>");

Console.WriteLine();
Console.WriteLine("<details>");
Console.WriteLine("<summary>📋 DETAILED CRAFTING PLAN</summary>");
Console.WriteLine();
var stepNumber = 1;
foreach (var (action, ing1, ing2, qty, details) in craftingPlan)
{
    if (action == "CREATE")
    {
        Console.WriteLine($"{stepNumber}. Combine **{ing1}** + **{ing2}** to create intermediate ingredient - {details}");
    }
    else
    {
        Console.WriteLine($"{stepNumber}. Combine **{ing1}** + **{ing2}** => {qty} x {targetedReward}");
    }
    stepNumber++;
}
Console.WriteLine();
Console.WriteLine("</details>");

Console.WriteLine();
Console.WriteLine("## 📊 RECIPE SUMMARY");
Console.WriteLine();
var recipeOrder = new List<(string Ingredient1, string Ingredient2)>();
var recipeCounts = new Dictionary<(string Ingredient1, string Ingredient2), int>();

foreach (var (action, ing1, ing2, qty, details) in craftingPlan)
{
    var key = (Ingredient1: ing1, Ingredient2: ing2);
    if (!recipeCounts.ContainsKey(key))
    {
        recipeOrder.Add(key);
    }
    recipeCounts[key] = recipeCounts.GetValueOrDefault(key, 0) + 1;
}

// Topologically sort so that recipes creating intermediate ingredients appear
// before recipes that consume them
var recipesInSummary = new HashSet<(string Ingredient1, string Ingredient2)>(recipeOrder);
var visited = new HashSet<(string Ingredient1, string Ingredient2)>();
var currentlyVisiting = new HashSet<(string Ingredient1, string Ingredient2)>();
var sortedRecipes = new List<(string Ingredient1, string Ingredient2)>();

void visitRecipe((string Ingredient1, string Ingredient2) recipe)
{
    if (visited.Contains(recipe)) return;
    if (!currentlyVisiting.Add(recipe))
    {
        // Cycle detected; skip to avoid infinite recursion
        return;
    }
    var (i1, i2) = recipe;
    // Visit prerequisite recipes first (those that create i1 or i2)
    if (creationRecipes.TryGetValue(i1, out var prereq1) && recipesInSummary.Contains(prereq1))
    {
        visitRecipe(prereq1);
    }
    if (creationRecipes.TryGetValue(i2, out var prereq2) && recipesInSummary.Contains(prereq2))
    {
        visitRecipe(prereq2);
    }
    currentlyVisiting.Remove(recipe);
    visited.Add(recipe);
    sortedRecipes.Add(recipe);
}

foreach (var recipe in recipeOrder)
{
    visitRecipe(recipe);
}

foreach (var (ing1, ing2) in sortedRecipes)
{
    var count = recipeCounts[(Ingredient1: ing1, Ingredient2: ing2)];
    var recipeResult = recipes[(Ingredient1: ing1, Ingredient2: ing2)];
    Console.WriteLine($"- **({ing1} + {ing2})** => {recipeResult.Quantity} x {recipeResult.Result}: Execute {count} time(s)");
}

// Start hidden section for Remaining Inventory
Console.WriteLine();
Console.WriteLine("<details>");
Console.WriteLine("<summary>📦 REMAINING INVENTORY (CSV FORMAT)</summary>");
Console.WriteLine();
Console.WriteLine("```csv");
Console.WriteLine("Ingredient,Quantity");
foreach (var ingredient in ingredients)
{
    Console.WriteLine($"{ingredient},{workingInventory.GetValueOrDefault(ingredient, 0)}");
}
Console.WriteLine("```");

// End Remaining Inventory section
Console.WriteLine();
Console.WriteLine("</details>");
