using Google.Protobuf.WellKnownTypes;
using PgQuery;
using PgQueryAnalyzerLib.AnalyzeContext;
using PgQueryAnalyzerLib.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PgQuery.AnalyzerLib.GenericWalkers.WalkerBase
{
    public abstract partial class GenericPgTreeWalkerBase
    {
        private void VisitCommonTableExpr(CommonTableExpr commonTableExpr, StmtsProcessingContext context)
        {
            ArgumentNullException.ThrowIfNull(commonTableExpr);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = commonTableExpr.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            context.PgTreeWalker.ProcessCommonTableExpr_DirectTraversal(node);
            VisitExpr(commonTableExpr.Ctequery, context);

            context.PgTreeWalker.ProcessCommonTableExpr_ReverseTraversal(node);
        }
    }
}
