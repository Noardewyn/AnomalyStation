// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The token index is a float (tg leaves it untyped), a missing token is null and a text read of one ("token(i)[1]") is
// the empty text, so a query that ends early is a parse error and never a runtime error. A query nested deeper than the stack allows is a
// parse error too (the port's addition: the parser is recursive and the query is typed by an admin). The depth is capped at MAX_NESTING
// levels, the same on every thread; the stack check in Nest is only the backstop, since the depth a stack allows depends on its size.
// The text of a parse error is html-encoded: it echoes the tokens of the query.

// tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:69
public partial class datum_sdql_parser : datum
{
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:51  SDQL2_VALID_OPTION_TYPES, SDQL2_VALID_OPTION_VALUES (file-local #defines, 11.4)
    private static readonly FrozenSet<string> SDQL2_VALID_OPTION_TYPES = new[] { "autogc", "priority", "proccall", "select", "sequential" }.ToFrozenSet(StringComparer.Ordinal);
    private static readonly FrozenSet<string> SDQL2_VALID_OPTION_VALUES = new[] { "async", "blocking", "force_nulls", "high", "keep_alive", "normal", "skip_nulls", "true" }.ToFrozenSet(StringComparer.Ordinal);

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:80
    public override async DmTask New(params object[] __extra)
    {
        query = Dm.arg(__extra, 0) as DmList;
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:83
    public virtual object parse_error(object error_message = null)
    {
        error = 1;
        to_chat(usr, span_warning(Dm.text("SDQL2 Parsing Error: []", html_encode(error_message))), confidential: TRUE);
        return query.Count + 1;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:88
    public virtual object parse()
    {
        tree = Dm.list();
        try
        {
            query_options(1, tree);
        }
        catch (InsufficientExecutionStackException)
        {
            parse_error("The query is nested too deeply.");
        }

        if (Dm.truthy(error))
            return Dm.list();
        return tree;
    }

    // The deepest nesting of a query: each recursive rule below takes one level for as long as it runs.
    // DEVIATION(DV1079): tg has no nesting limit; a deeper query is a parse error here, not a runtime error in BYOND.
    private const int MAX_NESTING = 1000;
    private int nesting;

    // Enters a level of nesting; past MAX_NESTING the query is too deep, and the level ends when its scope is disposed.
    private Level Nest()
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (nesting >= MAX_NESTING)
            throw new InsufficientExecutionStackException();
        nesting++;
        return new Level(this);
    }

    private readonly struct Level : IDisposable
    {
        private readonly datum_sdql_parser _parser;

        public Level(datum_sdql_parser parser) => _parser = parser;

        public void Dispose() => _parser.nesting--;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:97
    public virtual object token(object i = null)
    {
        float n = Dm.num(i);
        if (n >= 1 && n <= query.Count)
            return query[n];
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:104
    public virtual object tokens(object i = null, object num = null)
    {
        float n = Dm.num(i);
        float count = Dm.num(num);
        if (n + count <= query.Count)
            return query.Copy(n, n + count);
        return null;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:111
    public virtual object tokenl(object i = null) => LOWER_TEXT(token(i));

    // the text of the token at i: null is the end of the query
    private string tok(float i) => token(i) as string;

    // the lower case text of the token at i: the empty text at the end of the query
    private string tokl(float i) => (string)tokenl(i);

    // the first character of the token at i ("token(i)[1]"): the empty text at the end of the query
    private string tok1(float i)
    {
        string t = tok(i);
        return string.IsNullOrEmpty(t) ? "" : t.Substring(0, 1);
    }

    // node[++node.len] = value
    private static void add_slot(DmList node, object value)
    {
        node.len += 1;
        node[node.len] = value;
    }

    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:114
    public virtual void query_options(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        DmList options = Dm.list();
        if (tokl(pos) == "using")
            pos = Dm.num(option_assignments(pos + 1, node, options));
        query__proc(pos, node);
        if (Dm.truthy(Dm.length(options)))
            node["options"] = options;
    }

    //option_assignment: query_option '=' define
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:123
    public virtual object option_assignment(object i = null, DmList node = null, DmList assignment_list = null)
    {
        float pos = Dm.num(i);
        assignment_list ??= Dm.list();
        string type = tokl(pos);
        if (!SDQL2_VALID_OPTION_TYPES.Contains(type))
            parse_error(Dm.text("Invalid option type: []", type));
        if (tok(pos + 1) != "=")
            parse_error(Dm.text("Invalid option assignment symbol: []", tok(pos + 1)));
        string val = tokl(pos + 2);
        if (!SDQL2_VALID_OPTION_VALUES.Contains(val))
            parse_error(Dm.text("Invalid option value: []", val));
        assignment_list[type] = val;
        return pos + 3;
    }

    //option_assignments: option_assignment, [',' option_assignments]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:136
    public virtual object option_assignments(object i = null, DmList node = null, DmList store = null)
    {
        using var level = Nest();
        float pos = Dm.num(option_assignment(i, node, store));

        if (tok(pos) == ",")
            pos = Dm.num(option_assignments(pos + 1, node, store));

        return pos;
    }

    //query: select_query | delete_query | update_query
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:145
    public virtual void query__proc(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        query_type = tokl(pos);

        switch (Dm.str(query_type))
        {
            case "select":
                select_query(pos, node);
                break;
            case "delete":
                delete_query(pos, node);
                break;
            case "update":
                update_query(pos, node);
                break;
            case "call":
                call_query(pos, node);
                break;
            case "explain":
                Dm.append(node, "explain");
                node["explain"] = Dm.list();
                query__proc(pos + 1, node["explain"] as DmList);
                break;
        }
    }

    // select_query: 'SELECT' object_selectors
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:168
    public virtual object select_query(object i = null, DmList node = null)
    {
        DmList select = Dm.list();
        float pos = Dm.num(object_selectors(Dm.num(i) + 1, select));

        node["select"] = select;
        return pos;
    }

    //delete_query: 'DELETE' object_selectors
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:177
    public virtual object delete_query(object i = null, DmList node = null)
    {
        DmList select = Dm.list();
        float pos = Dm.num(object_selectors(Dm.num(i) + 1, select));

        node["delete"] = select;

        return pos;
    }

    //update_query: 'UPDATE' object_selectors 'SET' assignments
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:187
    public virtual object update_query(object i = null, DmList node = null)
    {
        DmList select = Dm.list();
        float pos = Dm.num(object_selectors(Dm.num(i) + 1, select));

        node["update"] = select;

        if (tokl(pos) != "set")
            pos = Dm.num(parse_error("UPDATE has misplaced SET"));

        DmList set_assignments = Dm.list();
        pos = Dm.num(assignments(pos + 1, set_assignments));

        node["set"] = set_assignments;

        return pos;
    }

    //call_query: 'CALL' call_function ['ON' object_selectors]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:205
    public virtual object call_query(object i = null, DmList node = null)
    {
        DmList func = Dm.list();
        float pos = Dm.num(variable(Dm.num(i) + 1, func)); // Yes technically does anything variable() matches but I don't care, if admins fuck up this badly then they shouldn't be allowed near SDQL.

        node["call"] = func;

        if (tokl(pos) != "on")
            return parse_error("You need to specify what to call ON.");

        DmList select = Dm.list();
        pos = Dm.num(object_selectors(pos + 1, select));

        node["on"] = select;

        return pos;
    }

    // object_selectors: select_item [('FROM' | 'IN') from_item] [modifier_list]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:222
    public virtual object object_selectors(object i = null, DmList node = null)
    {
        float pos = Dm.num(select_item(i, node));

        if (tokl(pos) == "from" || tokl(pos) == "in")
        {
            pos++;
            DmList from = Dm.list();
            pos = Dm.num(from_item(pos, from));
            add_slot(node, from);
        }
        else
            add_slot(node, Dm.list((object)"world"));

        pos = Dm.num(modifier_list(pos, node));
        return pos;
    }

    // modifier_list: ('WHERE' bool_expression | 'MAP' expression) [modifier_list]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:238
    public virtual object modifier_list(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        while (true)
        {
            if (tokl(pos) == "where")
            {
                pos++;
                Dm.append(node, "where");
                DmList expr = Dm.list();
                pos = Dm.num(bool_expression(pos, expr));
                add_slot(node, expr);
            }
            else if (tokl(pos) == "map")
            {
                pos++;
                Dm.append(node, "map");
                DmList expr = Dm.list();
                pos = Dm.num(expression(pos, expr));
                add_slot(node, expr);
            }
            else
                return pos;
        }
    }

    //select_list:select_item [',' select_list]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:258
    public virtual object select_list(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(select_item(i, node));

        if (tok(pos) == ",")
            pos = Dm.num(select_list(pos + 1, node));

        return pos;
    }

    //assignments: assignment, [',' assignments]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:267
    public virtual object assignments(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(assignment(i, node, null));

        if (tok(pos) == ",")
            pos = Dm.num(assignments(pos + 1, node));

        return pos;
    }

    //select_item: '*' | select_function | object_type
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:277
    public virtual object select_item(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        if (tok(pos) == "*")
        {
            Dm.append(node, "*");
            pos++;
        }
        else if (tok1(pos) == "/")
            pos = Dm.num(object_type(pos, node));
        else
            pos = Dm.num(parse_error("Expected '*' or type path for select item"));

        return pos;
    }

    // Standardized method for handling the IN/FROM and WHERE options.
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:291
    public virtual object selectors(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        while (Dm.truthy(token(pos)))
        {
            string tok_l = tokl(pos);
            if (tok_l == "from" || tok_l == "in")
            {
                DmList from = Dm.list();
                pos = Dm.num(from_item(pos + 1, from));

                node["from"] = from;
                continue;
            }

            if (tok_l == "where")
            {
                DmList where = Dm.list();
                pos = Dm.num(bool_expression(pos + 1, where));

                node["where"] = where;
                continue;
            }

            parse_error(Dm.text("Expected either FROM, IN or WHERE token, found [] instead.", token(pos)));
            return pos + 1;
        }

        if (node.Find("from") == 0)
            node["from"] = Dm.list((object)"world");

        return pos;
    }

    //from_item: 'world' | expression
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:317
    public virtual object from_item(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        if (tok(pos) == "world")
        {
            Dm.append(node, "world");
            pos++;
        }
        else
            pos = Dm.num(expression(pos, node));

        return pos;
    }

    //bool_expression: expression [bool_operator bool_expression]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:329
    public virtual object bool_expression(object i = null, DmList node = null)
    {
        using var level = Nest();
        DmList @bool = Dm.list();
        float pos = Dm.num(expression(i, @bool));

        add_slot(node, @bool);

        if (Dm.@in(tokl(pos), boolean_operators))
        {
            pos = Dm.num(bool_operator(pos, node));
            pos = Dm.num(bool_expression(pos, node));
        }

        return pos;
    }

    //assignment: <variable name> '=' expression
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:344
    public virtual object assignment(object i = null, DmList node = null, DmList assignment_list = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        assignment_list ??= Dm.list();
        Dm.append(assignment_list, token(pos));

        if (tok(pos + 1) == ".")
            pos = Dm.num(assignment(pos + 2, node, assignment_list));

        else if (tok(pos + 1) == "=")
        {
            DmList exp_list = Dm.list();
            node[assignment_list] = exp_list;

            pos = Dm.num(expression(pos + 2, exp_list));
        }

        else
            parse_error("Assignment expected, but no = found");

        return pos;
    }

    //variable: <variable name> | variable '.' variable | variable '[' <list index> ']' | '{' <ref as hex number> '}' | '(' expression ')' | call_function
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:363
    public virtual object variable(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        DmList L = Dm.list(new object[] { token(pos) });
        add_slot(node, L);

        if (tok(pos) == "{")
        {
            Dm.append(L, token(pos + 1));
            pos += 2;

            if (tok(pos) != "}")
                parse_error("Missing } at end of pointer.");
        }

        else if (tok(pos) == "(") // not a proc but an expression
        {
            DmList sub_expression = Dm.list();

            pos = Dm.num(expression(pos + 1, sub_expression));

            if (tok(pos) != ")")
                parse_error("Missing ) at end of expression.");

            add_slot(L, sub_expression);
        }

        if (tok(pos + 1) == ".")
        {
            Dm.append(L, ".");
            pos = Dm.num(variable(pos + 2, L));
        }

        else if (tok(pos + 1) == "(") // OH BOY PROC
        {
            DmList arguments = Dm.list();
            pos = Dm.num(call_function(pos, null, arguments));
            Dm.append(L, ":");
            add_slot(L, arguments);
        }

        else if (tok(pos + 1) == "[")
        {
            DmList expression_list = Dm.list();
            pos = Dm.num(expression(pos + 2, expression_list));
            if (tok(pos) != "]")
                parse_error("Missing ] at the end of list access.");

            Dm.append(L, "[");
            add_slot(L, expression_list);
            pos++;
        }

        else
            pos++;

        return pos;
    }

    //object_type: <type path>
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:411
    public virtual object object_type(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        if (tok1(pos) != "/")
            return parse_error("Expected type, but it didn't begin with /");

        Type path = text2path(tok(pos));
        if (path == null)
            return parse_error(Dm.text("Nonexistent type path: []", token(pos)));

        Dm.append(node, path);

        return pos + 1;
    }

    //comparator: '=' | '==' | '!=' | '<>' | '<' | '<=' | '>' | '>='
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:426
    public virtual object comparator(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        if (Dm.@in(tok(pos), comparators))
            Dm.append(node, token(pos));

        else
            parse_error(Dm.text("Unknown comparator []", token(pos)));

        return pos + 1;
    }

    //bool_operator: 'AND' | '&&' | 'OR' | '||'
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:438
    public virtual object bool_operator(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        if (Dm.@in(tokl(pos), Dm.list("and", "or", "&&", "||")))
            Dm.append(node, token(pos));

        else
            parse_error(Dm.text("Unknown comparator []", token(pos)));

        return pos + 1;
    }

    //string: ''' <some text> ''' | '"' <some text > '"'
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:450
    public virtual object @string(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);
        if (tok1(pos) is "'" or "\"")
            Dm.append(node, token(pos));

        else
            parse_error(Dm.text("Expected string but found '[]'", token(pos)));

        return pos + 1;
    }

    //array: '[' expression_list ']'
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:461
    public virtual object array(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        // Arrays get turned into this: list("[", list(exp_1a = exp_1b, ...), ...), "[" is to mark the next node as an array.
        if (tok1(pos) != "[")
        {
            parse_error(Dm.text("Expected an array but found '[]'", token(pos)));
            return pos + 1;
        }

        Dm.append(node, token(pos)); // Add the "["

        DmList expression_list = Dm.list();

        pos++;
        if (tok(pos) != "]")
        {
            DmList temp_expression_list = Dm.list();
            string tok_;
            do
            {
                tok_ = tok(pos);
                if (tok_ == "," || tok_ == ":")
                {
                    if (temp_expression_list == null)
                    {
                        parse_error("Found ',' or ':' without expression in an array.");
                        return pos + 1;
                    }

                    add_slot(expression_list, temp_expression_list);
                    temp_expression_list = null;
                    if (tok_ == ":")
                    {
                        temp_expression_list = Dm.list();
                        pos = Dm.num(expression(pos + 1, temp_expression_list));
                        expression_list[expression_list[expression_list.len]] = temp_expression_list;
                        temp_expression_list = null;
                        tok_ = tok(pos);
                        if (tok_ != ",")
                        {
                            if (tok_ == "]")
                                break;

                            parse_error(Dm.text("Expected ',' or ']' after array assoc value, but found '[]'", token(pos)));
                            return pos;
                        }
                    }

                    pos++;
                    continue;
                }

                temp_expression_list = Dm.list();
                pos = Dm.num(expression(pos, temp_expression_list));
            }
            while (Dm.truthy(token(pos)) && tok(pos) != "]");

            if (temp_expression_list != null)
                add_slot(expression_list, temp_expression_list);
        }

        add_slot(node, expression_list);

        return pos + 1;
    }

    //selectors_array: '@[' object_selectors ']'
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:514
    public virtual object selectors_array(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        if (tok(pos) == "@[")
        {
            Dm.append(node, token(pos++));
            if (tok(pos) != "]")
            {
                DmList select = Dm.list();
                pos = Dm.num(object_selectors(pos, select));
                add_slot(node, select);
                if (tok(pos) != "]")
                    parse_error(Dm.text("Expected ']' to close selector array, but found '[]'", token(pos)));
            }
            else
                parse_error("Selector array expected a selector, but found nothing");
        }
        else
            parse_error(Dm.text("Expected '@\\[' but found '[]'", token(pos)));

        return pos + 1;
    }

    //call_function: <function name> ['(' [arguments] ')']
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:531
    public virtual object call_function(object i = null, DmList node = null, DmList arguments = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        arguments ??= Dm.list();
        if (Dm.truthy(Dm.length(tokl(pos))))
        {
            string procname = "";
            if (tokl(pos) == "global" && tok(pos + 1) == ".") // Global proc.
            {
                pos += 2;
                procname = "global.";
            }
            if (node != null)
                Dm.append(node, procname + tok(pos));
            pos++;
            if (tok(pos) != "(")
                parse_error(Dm.text("Expected ( but found '[]'", token(pos)));

            else if (tok(pos + 1) != ")")
            {
                DmList temp_expression_list = Dm.list();
                do
                {
                    pos = Dm.num(expression(pos + 1, temp_expression_list));
                    if (tok(pos) == ",")
                    {
                        add_slot(arguments, temp_expression_list);
                        temp_expression_list = Dm.list();
                        continue;
                    }
                }
                while (Dm.truthy(token(pos)) && tok(pos) != ")");

                add_slot(arguments, temp_expression_list); // The code this is copy pasted from won't be executed when it's the last param, this fixes that.
            }
            else
                pos++;
        }
        else
            parse_error("Expected a function but found nothing");
        return pos + 1;
    }

    //expression: ( unary_expression | value ) [binary_operator expression]
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:561
    public virtual object expression(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);

        if (Dm.@in(tok(pos), unary_operators))
            pos = Dm.num(unary_expression(pos, node));

        else
            pos = Dm.num(value(pos, node));

        if (Dm.@in(tok(pos), binary_operators))
        {
            pos = Dm.num(binary_operator(pos, node));
            pos = Dm.num(expression(pos, node));
        }

        else if (Dm.@in(tok(pos), comparators))
        {
            pos = Dm.num(binary_operator(pos, node));

            DmList rhs = Dm.list();
            pos = Dm.num(expression(pos, rhs));

            add_slot(node, rhs);
        }

        return pos;
    }

    //unary_expression: unary_operator ( unary_expression | value )
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:586
    public virtual object unary_expression(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);

        if (Dm.@in(tok(pos), unary_operators))
        {
            DmList unary_exp = Dm.list();

            Dm.append(unary_exp, token(pos));
            pos++;

            if (Dm.@in(tok(pos), unary_operators))
                pos = Dm.num(unary_expression(pos, unary_exp));

            else
                pos = Dm.num(value(pos, unary_exp));

            add_slot(node, unary_exp);
        }

        else
            parse_error(Dm.text("Expected unary operator but found '[]'", token(pos)));

        return pos;
    }

    //binary_operator: comparator | '+' | '-' | '/' | '*' | '&' | '|' | '^' | '%'
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:610
    public virtual object binary_operator(object i = null, DmList node = null)
    {
        float pos = Dm.num(i);

        if (Dm.@in(tok(pos), binary_operators) || Dm.@in(tok(pos), comparators))
            Dm.append(node, token(pos));

        else
            parse_error(Dm.text("Unknown binary operator []", token(pos)));

        return pos + 1;
    }

    //value: variable | string | number | 'null' | object_type | array | selectors_array
    // tg: code/modules/admin/verbs/SDQL2/SDQL_2_parser.dm:622
    public virtual object value(object i = null, DmList node = null)
    {
        using var level = Nest();
        float pos = Dm.num(i);
        string text = tok(pos);
        if (text == "null")
        {
            Dm.append(node, "null");
            pos++;
        }

        else if (LOWER_TEXT(copytext(text, 1, 3)) == "0x" && Dm.isnum(hex2num(copytext(text, 3))))
        {
            Dm.append(node, hex2num(copytext(text, 3)));
            pos++;
        }

        else if (Dm.isnum(text2num(text)))
        {
            Dm.append(node, text2num(text));
            pos++;
        }

        else if (tok1(pos) is "'" or "\"")
            pos = Dm.num(@string(pos, node));

        else if (tok1(pos) == "[") // Start a list.
            pos = Dm.num(array(pos, node));

        else if (copytext(text, 1, 3) == "@[")
            pos = Dm.num(selectors_array(pos, node));

        else if (tok1(pos) == "/")
            pos = Dm.num(object_type(pos, node));

        else
            pos = Dm.num(variable(pos, node));

        return pos;
    }
}
