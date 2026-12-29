using System.Text.Json;
using HydroPinn.Core.Llm;
using HydroPinn.Core.Pinn;
using HydroPinn.Core.Rag;

namespace HydroPinn.Tests;

public class RetrievalAndPinnTests
{
    [Fact]
    public void RetrievalReturnsAttributedOfficialSource()
    {
        var kb = new KnowledgeBase(new[] { Path.Combine(TestPaths.KnowledgeDirectory, "cgwb_groundwater.jsonl") });

        var results = kb.Retrieve("Chennai aquifer management", 2);
        Assert.Equal("CGWB-CHENNAI-2017", results[0].Id);
        Assert.StartsWith("https://", results[0].SourceUrl);
        Assert.True(results[0].Score > 0);

        var arabicResults = kb.Retrieve("إدارة الخزانات الجوفية تشيناي", 2);
        Assert.Equal("CGWB-CHENNAI-2017", arabicResults[0].Id);
    }

    [Fact]
    public void SmallRetrievalEvalSetAndAbstention()
    {
        var kb = new KnowledgeBase(new[] { Path.Combine(TestPaths.KnowledgeDirectory, "cgwb_groundwater.jsonl") });
        var cases = new (string Query, string Expected)[]
        {
            ("Chennai aquifer management", "CGWB-CHENNAI-2017"),
            ("annual extractable groundwater resources India", "CGWB-GWR-2024"),
            ("piezometer datum tapped zone coordinates", "CGWB-PIEZOMETER-GUIDELINES"),
            ("high frequency groundwater data validation integration", "CGWB-HIGH-FREQUENCY-GUIDANCE"),
        };

        var hits = 0;
        foreach (var (query, expected) in cases)
        {
            var docs = kb.Retrieve(query, 1);
            if (docs.Count > 0 && docs[0].Id == expected)
            {
                hits++;
            }
        }

        Assert.Equal(cases.Length, hits);
        Assert.Empty(kb.Retrieve("moon phases and lunar craters", 4));
    }

    [Fact]
    public void FullCorpusLoadsBothFilesAndRejectsDuplicates()
    {
        var kb = KnowledgeBase.FromDirectory(TestPaths.KnowledgeDirectory);
        Assert.Equal(6, kb.Documents.Count);

        var duplicateFile = Path.Combine(TestPaths.KnowledgeDirectory, "egypt_groundwater.jsonl");
        Assert.Throws<InvalidOperationException>(() => { _ = new KnowledgeBase(new[] { duplicateFile, duplicateFile }); });
    }

    [Fact]
    public void ExtractiveAnswerIsAttributedAndLanguageMatched()
    {
        var kb = new KnowledgeBase(new[] { Path.Combine(TestPaths.KnowledgeDirectory, "cgwb_groundwater.jsonl") });
        const string question = "المياه الجوفية الاستخراج";
        var answer = ExtractiveAssistant.ExtractAnswer(question, kb.Retrieve(question));

        Assert.NotNull(answer);
        Assert.Contains("[CGWB-", answer);

        Assert.Null(ExtractiveAssistant.ExtractAnswer("groundwater", Array.Empty<RetrievedSource>()));
        Assert.Null(ExtractiveAssistant.ExtractAnswer("what is", Array.Empty<RetrievedSource>()));
    }

    [Fact]
    public void PinnDerivativeScalingAndFailClosedInference()
    {
        var inputScaler = new AffineScaler(0, 10, -1, 1);
        var outputScaler = new AffineScaler(0, 100, -1, 1);
        Assert.Equal(0.6, inputScaler.DerivativeToPhysical(3), 10);
        Assert.Equal(30, DerivativeScaling.FirstDerivativeToPhysical(3, inputScaler, outputScaler), 10);
        Assert.Equal(6, DerivativeScaling.SecondDerivativeToPhysical(3, inputScaler, outputScaler), 10);

        var standardizedHead = new StandardScaler(5, 2);
        Assert.Equal(1.2, DerivativeScaling.FirstDerivativeToPhysical(3, inputScaler, standardizedHead), 10);
        Assert.Equal(0.24, DerivativeScaling.SecondDerivativeToPhysical(3, inputScaler, standardizedHead), 10);
        Assert.Equal(0.5, standardizedHead.Scale, 10);

        var exception = Assert.Throws<InferenceUnavailableException>(() =>
            new PinnInferenceService().Predict(JsonDocument.Parse("{\"x\":1}").RootElement));
        Assert.Equal("MODEL_NOT_REGISTERED", exception.Code);

        var unvalidated = Assert.Throws<InferenceUnavailableException>(() =>
            new PinnInferenceService(new ModelManifest("id", "v1", "d1", "r1", "candidate",
                new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<double>>()))
                .Predict(JsonDocument.Parse("{}").RootElement));
        Assert.Equal("MODEL_NOT_VALIDATED", unvalidated.Code);

        Assert.Throws<ArgumentException>(() => { _ = new AffineScaler(1, 1); });
        Assert.Throws<ArgumentException>(() => { _ = new StandardScaler(0, 0); });
    }

    [Fact]
    public async Task LlmWithoutSecretIsDisabled()
    {
        var provider = new OpenAiResponsesProvider(apiKey: "", model: "test-model");
        // An empty explicit key falls back to OPENAI_API_KEY, so only assert the default environment state.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OPENAI_API_KEY")))
        {
            Assert.False(provider.Enabled);
            await Assert.ThrowsAsync<LlmUnavailableException>(() =>
                provider.AnswerAsync("Question", Array.Empty<RetrievedSource>()));
        }
    }

    [Fact]
    public void PinnDemoIsDisabledByDefault()
    {
        var demo = new PinnDemo(checkpointPath: "");
        Assert.False(demo.Configured);
        Assert.False(demo.Available);
        var exception = Assert.Throws<DemoUnavailableException>(() =>
            demo.Predict(JsonDocument.Parse("{\"x\":0.5,\"y\":0.5,\"t\":0.5}").RootElement));
        Assert.Contains("checkpoint", exception.Message, StringComparison.OrdinalIgnoreCase);

        var withCheckpoint = new PinnDemo(checkpointPath: "some.pt");
        Assert.True(withCheckpoint.Configured);
        Assert.False(withCheckpoint.Available);
        Assert.Throws<DemoUnavailableException>(() =>
            withCheckpoint.Predict(JsonDocument.Parse("{\"x\":0.5,\"y\":0.5,\"t\":0.5}").RootElement));
    }
}
