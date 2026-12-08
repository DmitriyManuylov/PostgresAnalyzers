using Google.Protobuf.WellKnownTypes;
using PgQuery;
using PgQueryAnalyzerLib.AnalyzeContext;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace PgQuery.AnalyzerLib.GenericWalkers.WalkerBase
{
    public abstract partial class GenericPgTreeWalkerBase
    {
        private void VisitPlAssignStmt(PLAssignStmt plAssignStmt, StmtsProcessingContext context)
        {
            ArgumentNullException.ThrowIfNull(plAssignStmt);

            var node = context.PgGenericNodes.Peek();

            node.LocationStart = plAssignStmt.Location;
            node.LocationEnd = context.ScanTokens.TryGetValue(node.LocationStart, out var value) ? value.End : node.LocationStart;

            context.PgTreeWalker.ProcessAssignStmt_DirectTraversal(node);

            if (plAssignStmt.Val is not null)
            {
                var selectStmt = new Node()
                {
                    SelectStmt = plAssignStmt.Val
                };

                VisitExpr(selectStmt, context);
            }

            context.PgTreeWalker.ProcessAssignStmt_ReverseTraversal(node);
        }
    }
}
