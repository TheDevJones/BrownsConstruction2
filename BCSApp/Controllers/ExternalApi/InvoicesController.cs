
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using BCSApp.Services.ExternalApi;
using BCSApp.Models.External;

namespace BCSApp.Controllers.ExternalApi
{
    [Route("api/external/invoices")]
    public class InvoicesController : Controller
    {
        private readonly IExternalApiService _api;

        public InvoicesController(IExternalApiService api)
        {
            _api = api;
        }

        [HttpGet("all")]
        public async Task<IActionResult> All() => Ok(await _api.GetAllInvoicesAsync());

        [HttpGet("{id}")]
        public async Task<IActionResult> Get(string id)
        {
            var item = await _api.GetInvoiceByIdAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpPost("create")]
        public async Task<IActionResult> Create([FromBody] Invoice invoice)
        {
            var created = await _api.CreateInvoiceAsync(invoice);
            return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
        }

        [HttpPut("update/{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] Invoice invoice)
        {
            var updated = await _api.UpdateInvoiceStatusAsync(id, invoice);
            return Ok(updated);
        }

        [HttpDelete("delete/{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var ok = await _api.DeleteInvoiceAsync(id);
            if (!ok) return BadRequest();
            return NoContent();
        }

        [HttpPost("paypal/create-order")]
        public async Task<IActionResult> CreateOrder([FromQuery] decimal amount, [FromQuery] string currency = "USD")
        {
            var orderId = await _api.CreatePaypalOrderAsync(amount, currency);
            return Ok(new { id = orderId });
        }

        [HttpPost("paypal/capture-payment")]
        public async Task<IActionResult> Capture([FromQuery] string orderId)
        {
            var ok = await _api.CapturePaypalPaymentAsync(orderId);
            return Ok(new { success = ok });
        }
    }
}
