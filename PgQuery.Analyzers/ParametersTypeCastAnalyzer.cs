using DataChangeAnalyzer.Models.DBModels;
using Google.Protobuf;
using PgQuery;
using PgQuery.AnalyzerLib.GenericWalkers;
using PgQuery.AnalyzerLib.GenericWalkers.Models.SemanticAnalyzer;
using PgQuery.AnalyzerLib.Services.Models.DbModels;
using PgQuery.Analyzers.Models.ParametersTypeCastAnalyzer;
using PgQuery.Parser;
using PgQueryAnalyzerLib.AnalyzeContext;
using PgQueryAnalyzerLib.GenericWalkers;
using PgQueryAnalyzerLib.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Analyzers
{
    public class ParametersTypeCastAnalyzer : GenericQuerySemanticAnalyzer
    {
        Dictionary<Scope, List<System.Action>> beforeScopeLeaveActions = [];

        private static List<string> Operations = new List<string>()
        {
            "=",
            "<>"
        };

        private List<ParameterTypeCastAnalyzeModel> analyzeModels = new();

        public ParametersTypeCastAnalyzer()
        {
        }

        public ParametersTypeCastAnalyzer(StmtsProcessingContext context) : base(context)
        {
        }

        protected override void ProcessDirectTraversal(PgGenericNode node)
        {
            
        }

        protected override void ProcessReverseTraversal(PgGenericNode node)
        {

        }

        protected override void BeforeLeaveScope()
        {
            if (!beforeScopeLeaveActions.TryGetValue(CurrentScope, out var scopeLeaveActions))
            {
                return;
            }

            foreach (System.Action action in scopeLeaveActions)
            {
                action();
            }

            beforeScopeLeaveActions.Remove(CurrentScope);
            var node = Context.PgGenericNodes.Peek();
        }

        protected override void ProcessSelectStmt_DirectTraversal(PgGenericNode node)
        {
            base.ProcessSelectStmt_DirectTraversal(node);

            beforeScopeLeaveActions.Add(CurrentScope, []);
        }

        protected override void ProcessUpdateStmt_DirectTraversal(PgGenericNode node)
        {
            base.ProcessUpdateStmt_DirectTraversal(node);

            beforeScopeLeaveActions.Add(CurrentScope, []);
        }

        protected override void ProcessDeleteStmt_DirectTraversal(PgGenericNode node)
        {
            base.ProcessDeleteStmt_DirectTraversal(node);

            beforeScopeLeaveActions.Add(CurrentScope, []);
        }

        protected override void ProcessSelectStmt_ReverseTraversal(PgGenericNode node)
        {
            base.ProcessSelectStmt_ReverseTraversal(node);
        }

        protected override void ProcessParamRef_ReverseTraversal(PgGenericNode node)
        {
            if (Context.PgGenericNodes.Any(item => item.PgNodeDialectType == PgNodeDialectType.PlPgSql))
            {
                return;
            }

            var whereClause = Context.GetNearestNodeByType(node => new List<string>
                {
                    nameof(SelectStmt.WhereClause),
                    nameof(SelectStmt.FromClause)
                }
            .Contains(node.SubOperation));

            if (!beforeScopeLeaveActions.TryGetValue(CurrentScope, out var scopeLeaveActions))
                return;

            if (whereClause is null)
            {
                return;
            }

            scopeLeaveActions.Add(() =>
            {
                var scope = CurrentScope as QueryScope;

                var paramRef = node.PgSqlNode.ParamRef;

                PgGenericNode typeCastStmt = null;
                string parameterName = Context.QueryParameters[paramRef.Number - 1];
                TableModel comparableTable = null;
                ColumnModel columnModel = null;

                Node nodeToCompare = null;
                ColumnRef columnRefToCompare = null;
                string columnRefName = null;

                var currentNode = node;
                var parentNode = node.Parent;

                while (parentNode is not null && parentNode.PgNodeDialectType == PgNodeDialectType.PgSql)
                {
                    nodeToCompare = null;

                    switch (parentNode?.PgSqlNode.NodeCase)
                    {
                        case Node.NodeOneofCase.TypeCast:
                            typeCastStmt = parentNode;
                            break;
                        case Node.NodeOneofCase.AExpr:
                            A_Expr expr = parentNode.PgSqlNode.AExpr;
                            var lexpr = expr.Lexpr;
                            var rexpr = expr.Rexpr;
                            string opname = expr.Name.First().String.Sval;

                            nodeToCompare = expr.Rexpr == currentNode.PgSqlNode ? expr.Lexpr : expr.Rexpr;
                            columnRefToCompare = nodeToCompare.NodeCase == Node.NodeOneofCase.ColumnRef ? nodeToCompare.ColumnRef : null;

                            break;
                        case Node.NodeOneofCase.SubLink:
                            SubLink subLink = parentNode.PgSqlNode.SubLink;

                            nodeToCompare = subLink.Subselect == currentNode.PgSqlNode ? subLink.Testexpr : null;
                            columnRefToCompare = nodeToCompare?.NodeCase == Node.NodeOneofCase.ColumnRef ? nodeToCompare.ColumnRef : null;

                            break;

                        default:
                            break;
                    }

                    currentNode = parentNode;
                    parentNode = parentNode.Parent;

                    if (columnRefToCompare is null)
                        continue;

                    var columnRef = columnRefToCompare;
                    var refNameList = columnRef.Fields.Select(field => field.String.Sval).ToList();

                    switch (refNameList.Count)
                    {
                        case 2:
                            columnRefName = refNameList[1];
                            (comparableTable, columnModel) = base.SearchColumnTableInScopeStack(refNameList[0], columnRefName);
                            break;
                        case 1:
                            columnRefName = refNameList[0];
                            (comparableTable, columnModel) = base.SearchColumnTableInScopeStack(null, columnRefName);
                            break;
                    }

                    break;
                }

                if (comparableTable is null)
                {
                    return;
                }

                var indices = comparableTable?.Indices.Where(index => index.Columns.Any(col => col.ColumnName == columnRefName));

                var parameterTypeCastAnalyzeModel = new ParameterTypeCastAnalyzeModel
                {
                    ParameterName = parameterName,
                    ComparableDBColumn = new PgQuery.AnalyzerLib.GenericWalkers.Models.SemanticAnalyzer.Results.ComparableDBColumn
                    {
                        SchemaName = comparableTable.DBSchemaModel?.Name,
                        TableName = comparableTable.Name,
                        ColumnName = columnModel.ColumnName,
                        ColumnType = columnModel.TypeName,
                        TypeMod = columnModel.TypeMode,
                        HasIndex = indices.Any(),
                    },
                };

                if (typeCastStmt != null)
                {
                    parameterTypeCastAnalyzeModel.HasCast = true;
                    parameterTypeCastAnalyzeModel.TypeCastName = typeCastStmt.PgSqlNode.TypeCast.TypeName.Names.LastOrDefault()?.String.Sval;
                    parameterTypeCastAnalyzeModel.TypeCastMod = typeCastStmt.PgSqlNode.TypeCast.TypeName.Typmods.FirstOrDefault()?.AConst?.Ival.Ival.ToString();
                    parameterTypeCastAnalyzeModel.IsArray = typeCastStmt.PgSqlNode.TypeCast.TypeName.ArrayBounds.Any();
                    parameterTypeCastAnalyzeModel.LocationStart = typeCastStmt.LocationStart;
                    parameterTypeCastAnalyzeModel.LocationEnd = typeCastStmt.LocationEnd;
                }
                else
                {
                    parameterTypeCastAnalyzeModel.LocationStart = node.LocationStart;
                    parameterTypeCastAnalyzeModel.LocationEnd = node.LocationEnd;
                    parameterTypeCastAnalyzeModel.HasCast = false;
                }

                analyzeModels.Add(parameterTypeCastAnalyzeModel);
            });

            base.ProcessParamRef_ReverseTraversal(node);
        }

        protected override void ProcessAExpr_DirectTraversal(PgGenericNode node)
        {
            base.ProcessAExpr_DirectTraversal(node);
        }

        public List<ParameterTypeCastAnalyzeModel> GetResult()
        {
            return analyzeModels;
        }
    }
}
