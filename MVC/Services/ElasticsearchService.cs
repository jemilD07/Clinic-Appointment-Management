using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Analysis;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Elastic.Transport;

namespace MVC.Services;

public class ElasticsearchService
{
    private readonly ElasticsearchClient _client;

    public ElasticsearchService(IConfiguration configuration)
    {
        var cloudId = configuration["Elasticsearch:CloudId"]!;
        var apiKey = configuration["Elasticsearch:ApiKey"]!;

        var settings = new ElasticsearchClientSettings(cloudId, new ApiKey(apiKey));
        _client = new ElasticsearchClient(settings);
    }

    // Index lifecycle 

    public async Task ResetIndicesAsync()
    {
        await TryDeleteAsync("clinic_patients");
        await TryDeleteAsync("clinic_appointments");
        await CreatePatientIndexAsync();
        await CreateAppointmentIndexAsync();
    }

    private async Task TryDeleteAsync(string name)
    {
        try { await _client.Indices.DeleteAsync(name); }
        catch { }
    }

    // Auto-creates the index when it is missing
    private async Task EnsureIndexExistsAsync(string indexName)
    {
        try
        {
            var exists = await _client.Indices.ExistsAsync(indexName);
            if (!exists.Exists)
            {
                Console.WriteLine($"⚠️ Index '{indexName}' not found — creating now.");
                if (indexName == "clinic_patients") await CreatePatientIndexAsync();
                else await CreateAppointmentIndexAsync();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️ EnsureIndexExists [{indexName}]: {ex.Message}");
        }
    }

    public async Task CreatePatientIndexAsync()
    {
        var response = await _client.Indices.CreateAsync("clinic_patients", c => c
            .Settings(s => s
                .NumberOfShards(1)
                .NumberOfReplicas(0)
                .Analysis(a => a
                    .Tokenizers(t => t
                        .EdgeNGram("edge_ngram_tokenizer", en => en
                            .MinGram(2).MaxGram(20)
                            .TokenChars(new[] { TokenChar.Letter, TokenChar.Digit })
                        )
                    )
                    .Analyzers(an => an
                        .Custom("edge_ngram_analyzer", ca => ca
                            .Tokenizer("edge_ngram_tokenizer")
                            .Filter(new[] { "lowercase" })
                        )
                    )
                )
            )
            .Mappings(m => m
                .Properties(p => p
                    .Keyword("patientId")
                    .Text("name", t => t
                        .Analyzer("edge_ngram_analyzer")
                        .SearchAnalyzer("standard")
                        .Fields(f => f.Keyword("keyword"))
                    )
                    .Text("email", t => t
                        .Analyzer("edge_ngram_analyzer")
                        .SearchAnalyzer("standard")
                    )
                    .Keyword("mobile")
                    .Keyword("gender")
                    .Date("createdAt")
                )
            )
        );
        if (!response.IsValidResponse)
            Console.WriteLine($"⚠️ CreatePatientIndex: {response.ElasticsearchServerError}");
    }

    public async Task CreateAppointmentIndexAsync()
    {
        var response = await _client.Indices.CreateAsync("clinic_appointments", c => c
            .Settings(s => s
                .NumberOfShards(1)
                .NumberOfReplicas(0)
                .Analysis(a => a
                    .Tokenizers(t => t
                        .EdgeNGram("edge_ngram_tokenizer", en => en
                            .MinGram(2).MaxGram(20)
                            .TokenChars(new[] { TokenChar.Letter, TokenChar.Digit })
                        )
                    )
                    .Analyzers(an => an
                        .Custom("edge_ngram_analyzer", ca => ca
                            .Tokenizer("edge_ngram_tokenizer")
                            .Filter(new[] { "lowercase" })
                        )
                    )
                )
            )
            .Mappings(m => m
                .Properties(p => p
                    .Keyword("appointmentId")   // searched via wildcard
                    .Keyword("patientId")
                    .Text("patientName", t => t
                        .Analyzer("edge_ngram_analyzer")
                        .SearchAnalyzer("standard")
                        .Fields(f => f.Keyword("keyword"))

                    )
                    .Text("departmentName", t => t
                        .Analyzer("edge_ngram_analyzer")
                        .SearchAnalyzer("standard")
                        .Fields(f => f.Keyword("keyword"))
                    )
                    .IntegerNumber("departmentId")
                    .Date("appointmentDate")
                    .Keyword("status")
                    .Date("createdAt")
                    .Date("updatedAt")
                )
            )
        );
        if (!response.IsValidResponse)
            Console.WriteLine($"⚠️ CreateAppointmentIndex: {response.ElasticsearchServerError}");
    }

    // Document operations

    // Full upsert
    public async Task IndexDocumentAsync<T>(T document, string indexName, string id) where T : class
    {
        var result = await _client.IndexAsync(document, i => i.Index(indexName).Id(id));
        if (!result.IsValidResponse)
            Console.WriteLine($"⚠️ IndexDocument [{indexName}/{id}]: {result.ElasticsearchServerError}");
    }

    // Partial update
    public async Task UpdateDocumentAsync(string indexName, string id, object partialDoc)
    {
        var result = await _client.UpdateAsync<object, object>(
            indexName, id,
            u => u.Doc(partialDoc).RetryOnConflict(3)
        );
        if (!result.IsValidResponse)
            Console.WriteLine($"⚠️ UpdateDocument [{indexName}/{id}]: {result.ElasticsearchServerError}");
    }

    // Search patients 

    public async Task<List<dynamic>> SearchPatientsAsync(string searchText)
    {
        await EnsureIndexExistsAsync("clinic_patients");

        var response = await _client.SearchAsync<dynamic>(s => s
            .Indices("clinic_patients")
            .Size(50)
            .Query(q => q
                .Bool(b => b
                    .Should(
                        sh => sh.MultiMatch(mm => mm
                            .Query(searchText.Trim())
                            .Fields(new[] { "patientId", "name^3", "email^2", "mobile" })
                            .Fuzziness(new Fuzziness("AUTO"))
                            .PrefixLength(1)
                            .Operator(Operator.Or)
                        ),
                        sh => sh.Wildcard(w => w
                            .Field("name.keyword")
                            .Value($"*{searchText.Trim().ToLower()}*")
                            .CaseInsensitive(true)
                        ),
                        sh => sh.Wildcard(w => w
                            .Field("email")
                            .Value($"*{searchText.Trim().ToLower()}*")
                            .CaseInsensitive(true)
                        ),
                         sh => sh.Wildcard(w => w
                            .Field("patientId")
                            .Value($"*{searchText.Trim().ToLower()}*")
                            .CaseInsensitive(true)
                        ),
                           sh => sh.Wildcard(w => w
                            .Field("mobile")
                            .Value($"*{searchText.Trim().ToLower()}*")
                            .CaseInsensitive(true)
                        )
                    )
                    .MinimumShouldMatch(1)
                )
            )
        );

        if (!response.IsValidResponse)
        {
            Console.WriteLine($"⚠️ SearchPatients: {response.ElasticsearchServerError}");
            return new List<dynamic>();
        }

        return response.Documents.Cast<dynamic>().ToList();
    }
    // Filter & search appointments

    public async Task<List<dynamic>> FilterAppointmentsAsync(
        string? searchText,
        int? departmentId,
        string? status,
        DateTime? date)
    {
        var mustQueries = new List<Action<QueryDescriptor<dynamic>>>();

        if (departmentId.HasValue)
            mustQueries.Add(m => m.Term(t => t.Field("departmentId").Value(departmentId.Value)));

        if (!string.IsNullOrEmpty(status))
            mustQueries.Add(m => m.Term(t => t.Field("status").Value(status)));

        if (date.HasValue)
            mustQueries.Add(m => m.Range(r => r.Date(dr => dr
                .Field("appointmentDate")
                .Gte(date.Value.Date)
                .Lte(date.Value.Date))));

        if (!string.IsNullOrEmpty(searchText))
        {
            mustQueries.Add(m => m.Bool(sb => sb
                .Should(
                    sh => sh.MultiMatch(mm => mm
                        .Query(searchText)
                        .Fields(new[] { "appointmentId", "patientName^3", "departmentName^2" })
                        .Fuzziness(new Fuzziness("AUTO"))
                    ),
                    sh => sh.Wildcard(w => w
                        .Field("patientName.keyword")
                        .Value($"*{searchText.ToLower()}*")
                        .CaseInsensitive(true)
                    ),
                    sh => sh.Wildcard(w => w
                        .Field("departmentName.keyword")
                        .Value($"*{searchText.ToLower()}*")
                        .CaseInsensitive(true)
                    ),
                      sh => sh.Wildcard(w => w
                        .Field("appointmentId")
                        .Value($"*{searchText.ToLower()}*")
                        .CaseInsensitive(true)
                    )
                )
                .MinimumShouldMatch(1)
            ));
        }

        SearchResponse<dynamic> response;

        if (mustQueries.Count == 0)
        {
            // No filters — use MatchAll query object directly
            var matchAllQuery = new MatchAllQuery();

            response = await _client.SearchAsync<dynamic>(s => s
                .Indices("clinic_appointments")
                .Size(10000)
                .Query(q => q.MatchAll(matchAllQuery))
            );
        }
        else
        {
            response = await _client.SearchAsync<dynamic>(s => s
                .Indices("clinic_appointments")
                .Size(10000)
                .Query(q => q.Bool(b => b.Must(mustQueries.ToArray())))
            );
        }

        if (!response.IsValidResponse)
        {
            Console.WriteLine($"⚠️ FilterAppointments: {response.ElasticsearchServerError}");
            return new List<dynamic>();
        }

        return response.Documents.ToList();
    }


}