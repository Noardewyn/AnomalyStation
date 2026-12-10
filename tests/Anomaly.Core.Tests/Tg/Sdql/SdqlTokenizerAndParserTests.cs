using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.Sdql;

/// <summary>
/// tg's SDQL2 tokenizer and parser (code/modules/admin/verbs/SDQL2): the token lists the tokenizer makes, the query trees the parser builds,
/// and the errors that are reported and not thrown. The trees are DM lists keyed by text (and by lists), read here the way the query does.
/// </summary>
public class SdqlTokenizerAndParserTests
{
    private static string[] Tokens(string query)
    {
        var w = new World();
        using (w.Enter())
        {
            DmList tokens = SDQL2_tokenize(query);
            return tokens == null ? null : Dm.each(tokens).Select(t => (string)t).ToArray();
        }
    }

    // the trees of the batch, or an empty list when a query of it does not parse
    private static T Parse<T>(string query, Func<DmList, T> read)
    {
        World w = TgTestWorld.Start(); // qdel of the parser needs the garbage subsystem
        using (w.Enter())
        {
            DmList tokens = SDQL2_tokenize(query);
            Assert.NotNull(tokens);
            return read(SDQL_parse(tokens));
        }
    }

    [Fact]
    public void WordsAndSingleCharactersAreTokens()
    {
        Assert.Equal(new[] { "SELECT", "/mob", "WHERE", "z", "==", "4" }, Tokens("SELECT /mob WHERE z == 4"));
        Assert.Equal(new[] { "CALL", "gib", "(", ")", "ON", "/mob" }, Tokens("CALL gib() ON /mob"));
        Assert.Equal(new[] { "a", ".", "b", "[", "2", "]", "+", "-", "1", ";", "x" }, Tokens("a.b[2]+-1;x"));
        Assert.Equal(new[] { "@[", "/area", "]", "{", "0x30000cc", "}" }, Tokens("@[/area ] {0x30000cc}"));
    }

    [Fact]
    public void TwoCharacterOperatorsAreOneToken()
    {
        Assert.Equal(new[] { "a", "==", "b", "!=", "c", "<=", "d", ">=", "e", "<>", "f", "<", "g", ">", "h", "=", "i" },
            Tokens("a == b != c <= d >= e <> f < g > h = i"));
        // the empty character at the end of the text matches the single operator too
        Assert.Equal(new[] { "a", "=" }, Tokens("a ="));
        Assert.Equal(new[] { "a", "<" }, Tokens("a <"));
    }

    [Fact]
    public void QuotedTextIsOneTokenWithItsQuotesAndADoubledQuoteIsOne()
    {
        Assert.Equal(new[] { "'a b'", "'it's'" }.Length, Tokens("'a b' 'it''s'").Length);
        Assert.Equal("'a b'", Tokens("'a b' x")[0]);
        Assert.Equal("'it's'", Tokens("'it''s'")[0]);
        Assert.Equal("\"a ( b\"", Tokens("\"a ( b\"")[0]);
        Assert.Equal(new[] { "x", "=", "'1;2'", ";", "y" }, Tokens("x='1;2';y"));
    }

    [Fact]
    public void ABadQuoteIsAnErrorTheTokenizerReportsWithNull()
    {
        Assert.Null(Tokens("x 'unterminated"));
        Assert.Null(Tokens("x \"unterminated"));
        Assert.Null(Tokens("word'quote'"));
        Assert.Null(Tokens("word\"quote\""));
    }

    [Fact]
    public void ASelectIsATreeOfItsTypeItsSourceAndItsModifiers()
    {
        string shape = Parse("SELECT /mob/living WHERE z == 4 MAP name", batch =>
        {
            Assert.Equal(1f, batch.len);
            var tree = (DmList)batch[1f];
            Assert.Equal("select", tree[1f]);
            var select = (DmList)tree["select"];
            Assert.Equal(typeof(mob_living), select[1f]); // the type path is a type
            Assert.Equal("world", ((DmList)select[2f])[1f]); // no IN: the world
            Assert.Equal("where", select[3f]);
            Assert.Equal("map", select[5f]);
            return "ok";
        });
        Assert.Equal("ok", shape);
    }

    [Fact]
    public void AnUpdateHasItsAssignmentsKeyedByTheListOfTheVarPath()
    {
        Parse("UPDATE /mob SET client.color = 'red', name = 1 + 2", batch =>
        {
            var tree = (DmList)batch[1f];
            Assert.Equal("update", tree[1f]);
            var assignments = (DmList)tree["set"];
            Assert.Equal(2f, assignments.len);
            var first = (DmList)assignments[1f]; // a key: the path of the var, a list
            Assert.Equal(new[] { "client", "color" }, Dm.each(first).Select(x => (string)x).ToArray());
            Assert.Equal("'red'", ((DmList)assignments[first])[1f]);
            var second = (DmList)assignments[2f];
            Assert.Equal(new object[] { 1f, "+", 2f }.Length, ((DmList)assignments[second]).len);
            return 0;
        });
    }

    [Fact]
    public void ACallHasItsFunctionWithItsArgumentsAndItsTargets()
    {
        Parse("CALL forceMove(1, 'x') ON /mob WHERE z > 1", batch =>
        {
            var tree = (DmList)batch[1f];
            var call = (DmList)tree["call"];
            var function = (DmList)call[1f];
            Assert.Equal("forceMove", function[1f]);
            Assert.Equal(":", function[2f]);
            Assert.Equal(2f, ((DmList)function[3f]).len); // two arguments
            Assert.Equal(typeof(mob), ((DmList)tree["on"])[1f]);
            return 0;
        });
    }

    [Fact]
    public void OptionsAndBatchesAndExplainAndNestedSelectors()
    {
        Parse("USING PROCCALL = BLOCKING, priority = HIGH SELECT /obj; DELETE /obj/item/crowbar", batch =>
        {
            Assert.Equal(2f, batch.len);
            var options = (DmList)((DmList)batch[1f])["options"];
            Assert.Equal("blocking", options["proccall"]);
            Assert.Equal("high", options["priority"]);
            Assert.Equal("delete", ((DmList)batch[2f])[1f]);
            return 0;
        });
        Parse("EXPLAIN SELECT /mob", batch =>
        {
            var tree = (DmList)batch[1f];
            Assert.Equal("explain", tree[1f]);
            Assert.Equal("select", ((DmList)tree["explain"])[1f]);
            return 0;
        });
        Parse("SELECT /mob IN @[/area MAP contents] WHERE !(z == 2) AND x >= 3 || y < 1", batch =>
        {
            Assert.Equal(1f, batch.len);
            return 0;
        });
        Parse("SELECT /obj MAP [a: 1, b: [2, 3], 4]", batch =>
        {
            Assert.Equal(1f, batch.len);
            return 0;
        });
    }

    [Fact]
    public void AnErrorMakesTheWholeBatchEmptyAndIsNeverAnException()
    {
        foreach (string query in new[]
        {
            "SELEKT /mob",                         // no query
            "SELECT",                              // no selector
            "SELECT mob",                          // no type path
            "SELECT /not/a/type",                  // an unknown type path
            "SELECT /obj/../../x",                 // a forged path
            "UPDATE /mob WHERE 1 name = 1",        // SET misplaced
            "UPDATE /mob SET name",                // no =
            "CALL gib()",                          // no ON
            "SELECT /mob; SELECT /not/a/type",     // the second of a batch
            "USING nothing = true SELECT /mob",    // an option that is none
            "USING select = nothing SELECT /mob",  // a value that is none
            "SELECT /obj WHERE (1",                // an expression never closed
        })
        {
            Assert.Equal(0f, Parse(query, batch => batch.len));
        }
    }

    [Fact]
    public void ADeeplyNestedQueryIsAParseErrorNotAStackOverflow()
    {
        Assert.Equal(0f, Parse("SELECT /obj MAP " + new string('[', 60000), batch => batch.len));
        Assert.Equal(0f, Parse("SELECT /obj WHERE " + new string('(', 60000), batch => batch.len));
        Assert.Equal(0f, Parse("SELECT /obj WHERE " + string.Concat(Enumerable.Repeat("a ", 30000)).Replace(" ", " AND "), batch => batch.len));
    }

    [Fact]
    public void TheNestingLimitRefusesTheSameQueryOnAThreadWithAVeryLargeStack()
    {
        // A thread with a big stack lets a plain stack check go much deeper (the Linux CI runners do); the limit is the same on every thread.
        string[] queries =
        {
            "SELECT /obj WHERE " + string.Concat(Enumerable.Repeat("a AND ", 30000)) + "a",
            "SELECT /obj MAP " + new string('[', 12000),
        };
        float[] lengths = null;
        Exception failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                lengths = queries.Select(query => Parse(query, batch => batch.len)).ToArray();
            }
            catch (Exception e)
            {
                failure = e;
            }
        }, 64 * 1024 * 1024);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(new float[] { 0f, 0f }, lengths);
    }
}
