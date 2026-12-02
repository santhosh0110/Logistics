using System.Security;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ShipFlow.Application.Common.Interfaces;
using ShipFlow.Application.Shipments;
using ShipFlow.Domain.Entities.Shipments;
using ShipFlow.Infrastructure.Persistence;

namespace ShipFlow.Infrastructure.Shipments;

public sealed class AwbGenerator : IAwbGenerator
{
    private readonly ShipFlowDbContext _dbContext;
    private readonly IDateTimeProvider _dateTimeProvider;

    public AwbGenerator(ShipFlowDbContext dbContext, IDateTimeProvider dateTimeProvider)
    {
        _dbContext = dbContext;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<string> GenerateNextAwbAsync(
        Guid companyId,
        string awbPrefix,
        CancellationToken cancellationToken = default)
    {
        var yearShort = _dateTimeProvider.UtcNow.Year % 100;
        var prefix = awbPrefix.Trim().ToUpperInvariant();

        var seq = await _dbContext.AwbSequences
            .FirstOrDefaultAsync(s => s.CompanyId == companyId && s.YearShort == yearShort, cancellationToken);

        if (seq is null)
        {
            seq = new AwbSequence
            {
                CompanyId = companyId,
                YearShort = yearShort,
                LastSequence = 0
            };
            _dbContext.AwbSequences.Add(seq);
        }

        string candidate;
        do
        {
            seq.LastSequence += 1;
            candidate = $"{prefix}{yearShort:D2}{seq.LastSequence:D8}";
        }
        while (await _dbContext.Shipments
            .IgnoreQueryFilters()
            .AnyAsync(s => s.AwbNumber == candidate, cancellationToken));

        return candidate;
    }
}

public sealed class LocalSvgBarcodeGenerator : IBarcodeGenerator
{
    public byte[] GenerateSvg(string content)
    {
        var safe = SecurityElement.Escape(content) ?? string.Empty;
        var sb = new StringBuilder();
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"280\" height=\"80\" viewBox=\"0 0 280 80\">");
        sb.Append("<rect width=\"280\" height=\"80\" fill=\"#ffffff\"/>");

        var x = 14;
        foreach (var ch in safe)
        {
            var barWidth = (ch % 3) + 1;
            sb.Append($"<rect x=\"{x}\" y=\"10\" width=\"{barWidth}\" height=\"46\" fill=\"#0f172a\"/>");
            x += barWidth + ((ch % 2) + 2);
            if (x > 266)
            {
                break;
            }
        }

        sb.Append($"<text x=\"140\" y=\"72\" text-anchor=\"middle\" font-family=\"monospace\" font-size=\"12\" fill=\"#0f172a\">{safe}</text>");
        sb.Append("</svg>");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
