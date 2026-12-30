using Microsoft.AspNetCore.Mvc;
using SQLPRofiler.Models;
using SQLPRofiler.Services;


namespace SQLPRofiler.Controllers
{
 

  

    public class ProfilerController : Controller
    {
        private readonly SqlProfilerService _profiler;

        public ProfilerController(SqlProfilerService profiler)
        {
            _profiler = profiler;
        }

        [HttpGet]
        public IActionResult Index()
        {
            ViewBag.IsRunning = _profiler.IsRunning;
            return View();
        }

        [HttpPost]
        public IActionResult Start([FromBody] ProfilerStartRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Server))
                return BadRequest(new { error = "Please enter a Server Name." });

            if (req.AuthType == "SQL" && string.IsNullOrWhiteSpace(req.Username))
                return BadRequest(new { error = "Please enter a Username for SQL Server Authentication." });

            try
            {
                _profiler.Start(req);
                return Ok(new { isRunning = _profiler.IsRunning });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = "Failed to start profiler: " + ex.Message });
            }
        }

        [HttpPost]
        public IActionResult Stop()
        {
            _profiler.Stop();
            return Ok(new { isRunning = _profiler.IsRunning });
        }

        [HttpPost]
        public IActionResult Clear()
        {
            _profiler.Clear();
            return Ok();
        }

        [HttpGet]
        public IActionResult GetEvents()
        {
            return Json(new
            {
                isRunning = _profiler.IsRunning,
                events = _profiler.GetLatestEvents()
            });
        }
    }
}
