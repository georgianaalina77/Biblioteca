using Microsoft.EntityFrameworkCore;
using Microsoft.ML;
using Microsoft.ML.Trainers;
using Biblioteca.Data;
using Biblioteca.Models;

namespace Biblioteca.Services;

public class RecommenderTrainer(LibraryContext db, IWebHostEnvironment env)
{
    public async Task<(double Rmse, int Count)> TrainAsync()
    {
        // 1. evaluările din baza de date, transformate în BookRating
        var rows = (await db.Rating.AsNoTracking()
                .Select(r => new { r.ReaderId, r.BookID, r.Stars })
                .ToListAsync())
            .Select(r => new BookRating { UserId = r.ReaderId, BookId = r.BookID, Rating = r.Stars })
            .ToList();

        if (rows.Count == 0)
            throw new InvalidOperationException("Nu există evaluări. Importați întâi book-ratings.csv.");

        // 2. același pipeline ca la Î4 (20 iterații, rank 16)
        var ml = new MLContext(seed: 1);
        IDataView data = ml.Data.LoadFromEnumerable(rows);
        var split = ml.Data.TrainTestSplit(data, testFraction: 0.2);

        var options = new MatrixFactorizationTrainer.Options
        {
            MatrixColumnIndexColumnName = "UserKey",
            MatrixRowIndexColumnName = "BookKey",
            LabelColumnName = "Label",
            NumberOfIterations = 20,
            ApproximationRank = 16
        };

        var pipeline = ml.Transforms.Conversion.MapValueToKey("UserKey", "UserId")
            .Append(ml.Transforms.Conversion.MapValueToKey("BookKey", "BookId"))
            .Append(ml.Recommendation().Trainers.MatrixFactorization(options));

        ITransformer model = pipeline.Fit(split.TrainSet);

        // 3. evaluare pe setul de test și salvarea modelului
        var m = ml.Regression.Evaluate(model.Transform(split.TestSet));

        var dir = Path.Combine(env.ContentRootPath, "MLModels");
        Directory.CreateDirectory(dir);
        ml.Model.Save(model, data.Schema, Path.Combine(dir, "BookRecommender.zip"));

        return (m.RootMeanSquaredError, rows.Count);
    }
}