using Dapper;
using DataChangeAnalyzer.Models.DBModels;
using PgQuery.AnalyzerLib.GenericWalkers.Models.SemanticAnalyzer;
using PgQuery.AnalyzerLib.GenericWalkers.WalkerBase;
using PgQuery.AnalyzerLib.Services.Models.DbModels;
using PgQueryAnalyzerLib.AnalyzeContext;
using PgQueryAnalyzerLib.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PgQuery.AnalyzerLib.GenericWalkers
{
    public abstract class GenericQuerySemanticAnalyzer : GenericPgTreeWalkerBase
    {
        public Stack<Scope> ScopeStack = new Stack<Scope>();

        public Scope CurrentScope
        {
            get
            {
                return ScopeStack.Peek();
            }
        }

        private TableModel LastSubqueryTable { get; set; }

        public GenericQuerySemanticAnalyzer() : base() 
        {
            
        }

        public GenericQuerySemanticAnalyzer(StmtsProcessingContext context) : base(context)
        {

        }

        protected virtual void BeforeLeaveScope()
        {

        }

        protected override void ProcessSelectStmt_DirectTraversal(PgGenericNode node)
        {
            var scope = new QueryScope(node);

            ScopeStack.Push(scope);

            var parentScope = ScopeStack.Count > 1 ? ScopeStack.ToList()[1] as QueryScope : null;

            var selectStmt = node.PgSqlNode.SelectStmt;

            //if (selectStmt.WithClause is not null)
            //{
            //    foreach (var cte in selectStmt.WithClause.Ctes)
            //    {
            //        ProcessCTEDirect(cte.CommonTableExpr);
            //    }
            //}

            //if (selectStmt.FromClause is not null)
            //{
            //    foreach (var from in selectStmt.FromClause)
            //    {
            //        switch (from.NodeCase)
            //        {
            //            case Node.NodeOneofCase.RangeVar:
            //                ProcessRangeVarReverse(from.RangeVar);
            //                break;

            //            case Node.NodeOneofCase.JoinExpr:
            //                ProcessJoinExpr(from.JoinExpr);
            //                break;
            //            default:
            //                continue;
            //        }
            //    }
            //}

            base.ProcessSelectStmt_DirectTraversal(node);
        }

        protected override void ProcessSelectStmt_ReverseTraversal(PgGenericNode node)
        {
            var scope = ScopeStack.Pop() as QueryScope;
            var parentScope = ScopeStack.TryPeek(out var value) ? value as QueryScope : null;
            ScopeStack.Push(scope);
            var selectStmt = node.PgSqlNode.SelectStmt;

            if (parentScope is null || node.Parent is null || node.Parent.PgNodeDialectType == PgNodeDialectType.PlPgSql)
            {
                BeforeLeaveScope();
                ScopeStack.Pop();
                base.ProcessSelectStmt_ReverseTraversal(node);

                return;
            }

            var table = new TableModel
            {
                Columns = new List<Services.Models.DbModels.ColumnModel>()
            };

            var colrefs = selectStmt
                .TargetList
                .Where(item => item.ResTarget?.Val?.ColumnRef is not null);
                
            var resTargets = colrefs;

            foreach (var resTarget in selectStmt.TargetList.Select(item => item.ResTarget))
            {
                switch (resTarget.Val.NodeCase)
                {
                    case Node.NodeOneofCase.ColumnRef:
                        var colref = resTarget.Val.ColumnRef;

                        switch (colref.Fields.Count)
                        {
                            case 2:
                                string tableName = colref.Fields.First().String.Sval;

                                switch (colref.Fields[1].NodeCase)
                                {
                                    case Node.NodeOneofCase.AStar:
                                        table.Columns.AddRange(SearchTableInScopeStack(tableName).Columns);
                                        break;

                                    case Node.NodeOneofCase.String:
                                        var colModel = SearchColumnTableInScopeStack(tableName, colref.Fields[1].String.Sval);

                                        if (colModel.ColumnModel is not null)
                                            colModel.ColumnModel.ColumnName = !string.IsNullOrWhiteSpace(resTarget.Name) ? resTarget.Name : colref.Fields[1].String.Sval;

                                        table.Columns.Add(colModel.ColumnModel ?? new ColumnModel()
                                            {
                                                ColumnName = !string.IsNullOrWhiteSpace(resTarget.Name) ? resTarget.Name : colref.Fields[1].String.Sval
                                            });
                                        break;
                                }
                                break;

                            case 1:
                                switch (colref.Fields[0].NodeCase)
                                {
                                    case Node.NodeOneofCase.AStar:
                                        table.Columns.AddRange(scope.ScopeTablesList.SelectMany(tb => tb.Table.Columns));
                                        break;

                                    case Node.NodeOneofCase.String:
                                        var colModel = SearchColumnTableInScopeStack(null, colref.Fields[0].String.Sval);

                                        if (colModel.ColumnModel is not null)
                                            colModel.ColumnModel.ColumnName = !string.IsNullOrWhiteSpace(resTarget.Name) ? resTarget.Name : colref.Fields[0].String.Sval;

                                        table.Columns.Add(colModel.ColumnModel ?? new ColumnModel()
                                        {
                                            ColumnName = !string.IsNullOrWhiteSpace(resTarget.Name) ? resTarget.Name : colref.Fields[0].String.Sval
                                        });
                                        break;
                                }
                                break;

                            default:
                                break;
                        }

                        break;

                    default:
                        table.Columns.Add(new ColumnModel
                        {
                            ColumnName = resTarget.Name,
                        });

                        break;
                }
            }

            switch (node.Parent.PgSqlNode.NodeCase)
            {
                case Node.NodeOneofCase.RangeSubselect:
                    var subquery = parentScope.SubqueryTables.FirstOrDefault(item => item.SubqueryNode == node.PgSqlNode);
                    table.Name = subquery.Table?.Name;
                    subquery.Table = table;
                    break;
                case Node.NodeOneofCase.CommonTableExpr:
                    var cte = parentScope.CTEList.FirstOrDefault(item => item.CTEQuery == node.PgSqlNode);
                    table.Name = cte.CTEName;
                    cte.Table = table;
                    break;
                default:
                    break;
            }

            BeforeLeaveScope();

            ScopeStack.Pop();

            base.ProcessSelectStmt_ReverseTraversal(node);
        }

        protected override void ProcessUpdateStmt_DirectTraversal(PgGenericNode node)
        {
            base.ProcessUpdateStmt_DirectTraversal(node);

            var scope = new QueryScope(node);

            ScopeStack.Push(scope);

            var updateStmt = node.PgSqlNode.UpdateStmt;

            ProcessRangeVarReverse(updateStmt.Relation);
        }

        protected override void ProcessUpdateStmt_ReverseTraversal(PgGenericNode node)
        {
            BeforeLeaveScope();
            var scope = ScopeStack.Pop() as QueryScope;

            base.ProcessUpdateStmt_ReverseTraversal(node);
        }

        protected override void ProcessDeleteStmt_DirectTraversal(PgGenericNode node)
        {
            base.ProcessDeleteStmt_DirectTraversal(node);

            var scope = new QueryScope(node);
            ScopeStack.Push(scope);

            var deleteStmt = node.PgSqlNode.DeleteStmt;

            ProcessRangeVarReverse(deleteStmt.Relation);
        }

        protected override void ProcessDeleteStmt_ReverseTraversal(PgGenericNode node)
        {
            BeforeLeaveScope();
            var scope = ScopeStack.Pop() as QueryScope;

            base.ProcessDeleteStmt_ReverseTraversal(node);
        }

        protected override void ProcessRangeVar_DirectTraversal(PgGenericNode node)
        {
            base.ProcessRangeVar_DirectTraversal(node);

            var rangeVar = node.PgSqlNode.RangeVar;

            var currentScope = this.CurrentScope as QueryScope;

        }

        protected override void ProcessRangeVar_ReverseTraversal(PgGenericNode node)
        {
            var rangeVar = node.PgSqlNode.RangeVar;

            var currentScope = this.CurrentScope as QueryScope;

            TableModel tableModel;

            try
            {
                tableModel = Context.GetDBTableModel(rangeVar.Schemaname, rangeVar.Relname)
                    ?? currentScope.SubqueryTables.FirstOrDefault(item => item.Table.Name == rangeVar.Relname)?.Table
                    ?? SearchCTEInScopeStack(rangeVar.Relname);

                if (tableModel is not null)
                {
                    var item = (rangeVar.Alias?.Aliasname, tableModel);

                    currentScope.ScopeTablesList.Add(item);
                }
            }
            catch
            {
                throw;
            }

            base.ProcessRangeVar_ReverseTraversal(node);
        }

        protected override void ProcessRangeFunction_DirectTraversal(PgGenericNode node)
        {
            var rangeFunction = node.PgSqlNode.RangeFunction;
            var currentScope = ScopeStack.Peek() as QueryScope;

            //currentScope.SubqueryTables.Add(new SubqueryModel
            //{
            //    Alias = funcCall.Al
            //    Table = new TableModel
            //    {
            //        Name = rangeFunction.Functions.Count > 1 ? rangeFunction.Functions[1]..Funcname[1].String.Sval : funcCall.Funcname[0].String.Sval
            //    },
            //    SubqueryNode = cte.Ctequery
            //});

            base.ProcessRangeFunction_DirectTraversal(node);
        }

        protected override void ProcessRangeFunction_ReverseTraversal(PgGenericNode node)
        {
            base.ProcessRangeFunction_ReverseTraversal(node);
        }

        protected override void ProcessFuncCall_DirectTraversal(PgGenericNode node)
        {
            var funcCall = node.PgSqlNode.FuncCall;
            var currentScope = ScopeStack.Peek() as QueryScope;

            base.ProcessFuncCall_DirectTraversal(node);
        }

        protected override void ProcessFuncCall_ReverseTraversal(PgGenericNode node)
        {
            var scope = ScopeStack.Peek() as QueryScope;

            base.ProcessFuncCall_ReverseTraversal(node);
        }


        protected override void ProcessCommonTableExpr_DirectTraversal(PgGenericNode node)
        {
            var cte = node.PgSqlNode.CommonTableExpr;
            var currentScope = ScopeStack.Peek() as QueryScope;

            currentScope.CTEList.Add(new CTEModel
            {
                CTEName = cte.Ctename,
                Table = new TableModel
                {
                    Name = cte.Ctename,
                },
                CTEQuery = cte.Ctequery,
            });

            base.ProcessCommonTableExpr_DirectTraversal(node);
        }

        protected override void ProcessCommonTableExpr_ReverseTraversal(PgGenericNode node)
        {
            var scope = ScopeStack.Peek() as QueryScope;

            var cte = node.PgSqlNode.CommonTableExpr;
            
            //var cteQuery = scope.CTEList.FirstOrDefault(item => item.CTEQuery == cte.Ctequery);
            //var table = cteQuery.Table;
            //scope.ScopeTablesList.Add()

            base.ProcessCommonTableExpr_ReverseTraversal(node);
        }

        protected override void ProcessRangeSubselect_DirectTraversal(PgGenericNode node)
        {
            var subselect = node.PgSqlNode.RangeSubselect;
            var currentScope = ScopeStack.Peek() as QueryScope;

            currentScope.SubqueryTables.Add(new SubqueryModel
            {
                Alias = subselect.Alias.Aliasname,
                SubqueryNode = subselect.Subquery,
            });

            base.ProcessRangeSubselect_DirectTraversal(node);
        }

        protected override void ProcessRangeSubselect_ReverseTraversal(PgGenericNode node)
        {
            var scope = ScopeStack.Peek() as QueryScope;

            var rangeSubselect = node.PgSqlNode.RangeSubselect;

            var subquery = scope.SubqueryTables.FirstOrDefault(item => item.SubqueryNode == rangeSubselect.Subquery);
            var table = subquery.Table;
            scope.ScopeTablesList.Add((rangeSubselect.Alias.Aliasname, table));

            base.ProcessRangeSubselect_ReverseTraversal(node);
        }

        protected (TableModel TableModel, ColumnModel ColumnModel) SearchColumnTableInScopeStack(string alias, string columnName)
        {
            (TableModel TableModel, ColumnModel ColumnModel) result = default;

            foreach(var scope in ScopeStack)
            {
                var queryScope = scope as QueryScope;

                if (queryScope is null)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(alias))
                {
                    ColumnModel columnModel = null;

                    result = (queryScope.ScopeTablesList.FirstOrDefault(item => item.Table.Columns.Any(col =>
                    {
                        if (col.ColumnName != columnName)
                        {
                            return false;
                        }

                        columnModel = col;
                        return true;
                    })).Table, columnModel?.Clone());
                }
                else
                {
                    ColumnModel columnModel = null;

                    result = (queryScope?.ScopeTablesList.FirstOrDefault(item => (item.Alias ?? item.Table.Name) == alias && item.Table.Columns.Any(col => 
                    {
                        if (col.ColumnName != columnName)
                            return false;

                        columnModel = col;
                        return true;
                    })).Table, columnModel?.Clone());
                }

                if(result.ColumnModel is not null)
                {
                    break;
                }
            }

            return result;
        }

        protected TableModel SearchTableInScopeStack(string alias)
        {
            TableModel result = default;
            foreach (var scope in ScopeStack)
            {
                var queryScope = scope as QueryScope;

                if (queryScope is null)
                {
                    continue;
                }

                result = queryScope?.ScopeTablesList.FirstOrDefault(item => (item.Alias ?? item.Table.Name) == alias).Table;

                if (result is not null)
                {
                    break;
                }
            }

            return result;
        }

        private void ProcessCTEDirect(CommonTableExpr cte)
        {
            var currentScope = this.CurrentScope as QueryScope;

            var currentNode = this.Context.PgGenericNodes.Peek();

            try
            {
                SubqueryModel subqueryModel = currentScope.SubqueryTables.FirstOrDefault(item => item.ParentNode.CommonTableExpr == cte);
                subqueryModel.Table.Name = cte.Ctename;
            }
            catch
            {

            }
        }

        private void ProcessJoinExpr(JoinExpr joinExpr)
        {
            var larg = joinExpr.Larg;
            var rarg = joinExpr.Rarg;

            switch (larg.NodeCase)
            {
                case Node.NodeOneofCase.JoinExpr:
                    ProcessJoinExpr(larg.JoinExpr);
                    break;
                case Node.NodeOneofCase.RangeVar:
                    ProcessRangeVarReverse(larg.RangeVar);
                    break;
                case Node.NodeOneofCase.RangeSubselect:
                    ProcessRangeSubselectDirect(larg.RangeSubselect);
                    break;
                case Node.NodeOneofCase.RangeFunction:
                    ProcessRangeFunctionDirect(larg.RangeFunction);
                    break;
            }

            switch (rarg.NodeCase)
            {
                case Node.NodeOneofCase.JoinExpr:
                    ProcessJoinExpr(rarg.JoinExpr);
                    break;
                case Node.NodeOneofCase.RangeVar:
                    ProcessRangeVarReverse(rarg.RangeVar);
                    break;
                case Node.NodeOneofCase.RangeSubselect:
                    ProcessRangeSubselectDirect(rarg.RangeSubselect);
                    break;
                case Node.NodeOneofCase.RangeFunction:
                    ProcessRangeFunctionDirect(rarg.RangeFunction);
                    break;
            }
        }

        private void ProcessRangeVarDirect(RangeVar rangeVar)
        {
            var currentScope = this.CurrentScope as QueryScope;

            TableModel tableModel;

            try
            {
                tableModel = Context.GetDBTableModel(rangeVar.Schemaname, rangeVar.Relname)
                    ?? currentScope.SubqueryTables.FirstOrDefault(item => item.Table.Name == rangeVar.Relname)?.Table
                    ?? throw new Exception();

                var item = (rangeVar.Alias?.Aliasname, tableModel);

                currentScope.ScopeTablesList.Add(item);
            }
            catch
            {
                throw;
            }
        }

        private void ProcessRangeVarReverse(RangeVar rangeVar)
        {
            var currentScope = this.CurrentScope as QueryScope;

            TableModel tableModel;

            try
            {
                tableModel = Context.GetDBTableModel(rangeVar.Schemaname, rangeVar.Relname);

                tableModel ??= currentScope.SubqueryTables.FirstOrDefault(item => item.Table.Name == rangeVar.Relname)?.Table;

                var item = (rangeVar.Alias?.Aliasname, tableModel);

                currentScope.ScopeTablesList.Add(item);
            }
            catch
            {

            }
        }

        private void ProcessRangeSubselectDirect(RangeSubselect rangeSubselect)
        {
            var currentScope = this.CurrentScope as QueryScope;

            if (string.IsNullOrWhiteSpace(rangeSubselect?.Alias.Aliasname))
                throw new Exception();

            try
            {
                SubqueryModel subqueryModel = new SubqueryModel()
                {
                    Alias = rangeSubselect.Alias.Aliasname,
                    Table = new TableModel
                    {
                        Name = rangeSubselect.Alias.Aliasname,
                    }
                };

                currentScope.SubqueryTables.Add(subqueryModel);

                var item = (rangeSubselect.Alias?.Aliasname, subqueryModel.Table);

                currentScope.ScopeTablesList.Add(item);
            }
            catch
            {
                throw;
            }
        }

        private void ProcessRangeSubselectReverse(RangeSubselect rangeSubselect)
        {
            var currentScope = this.CurrentScope as QueryScope;

            if (string.IsNullOrWhiteSpace(rangeSubselect?.Alias.Aliasname))
                throw new Exception();

            try
            {
                SubqueryModel subqueryModel = currentScope.SubqueryTables.FirstOrDefault(item => item.ParentNode.RangeSubselect == rangeSubselect);

                subqueryModel.Table.Name = rangeSubselect?.Alias?.Aliasname;

                var item = (rangeSubselect.Alias?.Aliasname, subqueryModel.Table);

                currentScope.ScopeTablesList.Add(item);
            }
            catch
            {
                throw;
            }
        }

        private void ProcessRangeFunctionDirect(RangeFunction rangeFunction)
        {
            var currentScope = this.CurrentScope as QueryScope;

            var currentNode = this.Context.PgGenericNodes.Peek();

            TableModel tableModel;

            try
            {
                var funcCall = rangeFunction.Functions
                .FirstOrDefault()?.List.Items.FirstOrDefault()?.FuncCall;

                var funcNameList = funcCall.Funcname;

                string funcNsp = null;
                string funcName = null;

                switch (funcNameList.Count)
                {
                    case 1:
                        funcName = funcNameList.First().String.Sval;
                        break;
                    case 2:
                        funcNsp = funcNameList.First().String.Sval;
                        funcName = funcNameList.Last().String.Sval;
                        break;
                }

                var function = Context.DBFunctionList.FirstOrDefault(item => item.NspName == funcNsp && item.FuncName == funcName);

                tableModel = new TableModel
                {
                    Name = rangeFunction.Alias.Aliasname
                };

                SubqueryModel subqueryModel = new SubqueryModel
                {
                    Alias = rangeFunction.Alias.Aliasname,
                    Table = tableModel,
                    SubqueryNode = currentNode.PgSqlNode
                };

                currentScope.SubqueryTables.Add(subqueryModel);
            }
            catch
            {

            }
        }

        public TableModel SearchCTEInScopeStack(string name)
        {
            foreach(var scope in ScopeStack)
            {
                if (scope is not QueryScope queryScope)
                {
                    throw new Exception();
                }

                var table = queryScope.CTEList.FirstOrDefault(item => item.CTEName == name)?.Table;

                if (table is not null)
                    return table;
            }

            return null;
        }
    }
}
