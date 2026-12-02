// Shared helpers for the Job Management dashboard pages.

// POSTs the given fields as a form body to a dashboard route, with Hangfire's antiforgery header.
// Routes that change state accept POST only.
function jobManagementPost(url, fields) {
    var formData = new FormData();
    Object.keys(fields || {}).forEach(function (key) {
        var value = fields[key];
        formData.append(key, value === undefined || value === null ? '' : value);
    });

    var headers = {};
    var csrfHeader = $('meta[name="csrf-header"]').attr('content');
    var csrfToken = $('meta[name="csrf-token"]').attr('content');
    if (csrfHeader && csrfToken) {
        headers[csrfHeader] = csrfToken;
    }

    return axios.post(url, formData, { headers: headers });
}
