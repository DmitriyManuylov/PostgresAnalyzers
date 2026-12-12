using PgQuery;
using PgQueryAnalyzerLib.AnalyzeContext;
using PgQueryAnalyzerLib.GenericWalkers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace PgQuery.AnalyzerLib.GenericWalkers.WalkerBase
{
    public abstract partial class GenericPgTreeWalkerBase
    {
        private void VisitAConstExpr(A_Const aConst, StmtsProcessingContext context)
        {

            ArgumentNullException.ThrowIfNull(aConst);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = aConst.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            context.PgTreeWalker.ProcessAConst_DirectTraversal(node);

            context.PgTreeWalker.ProcessAConst_ReverseTraversal(node);
        }
    }
}
