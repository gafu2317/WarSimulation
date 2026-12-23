mergeInto(LibraryManager.library, {
  CountryDevCsv_Download: function(filenamePtr, contentPtr) {
    var filename = UTF8ToString(filenamePtr);
    var content = UTF8ToString(contentPtr);
    var blob = new Blob(['\uFEFF' + content], { type: 'text/csv;charset=utf-8;' });
    var url = URL.createObjectURL(blob);
    var link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    setTimeout(function() { URL.revokeObjectURL(url); }, 1000);
  },
  CountryDevCsv_Upload: function(receiverPtr, methodPtr, errorMethodPtr) {
    var receiver = UTF8ToString(receiverPtr);
    var method = UTF8ToString(methodPtr);
    var errorMethod = UTF8ToString(errorMethodPtr);
    if (window._countryDevCsvInput && window._countryDevCsvInput.parentNode) {
      window._countryDevCsvInput.parentNode.removeChild(window._countryDevCsvInput);
    }
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = '.csv,text/csv,text/plain';
    input.style.display = 'none';
    function cleanup() {
      if (input.parentNode) input.parentNode.removeChild(input);
      if (window._countryDevCsvInput === input) window._countryDevCsvInput = null;
    }
    input.onchange = function() {
      var file = input.files && input.files[0];
      if (!file) { cleanup(); return; }
      var reader = new FileReader();
      reader.onload = function() {
        SendMessage(receiver, method, String(reader.result || ''));
        cleanup();
      };
      reader.onerror = function() {
        SendMessage(receiver, errorMethod, 'CSVファイルを読み込めなかった');
        cleanup();
      };
      reader.readAsText(file, 'utf-8');
    };
    input.oncancel = cleanup;
    document.body.appendChild(input);
    window._countryDevCsvInput = input;
    input.click();
  },
  CountryDevCsv_Copy: function(contentPtr, receiverPtr, okMethodPtr, errorMethodPtr) {
    var text = UTF8ToString(contentPtr);
    var receiver = UTF8ToString(receiverPtr);
    var okMethod = UTF8ToString(okMethodPtr);
    var errorMethod = UTF8ToString(errorMethodPtr);
    var okMsg = 'CSVテキストをクリップボードへコピーした';
    var errMsg = 'コピーできなかった（入力欄から手動でコピーできる）';
    function fallbackCopy() {
      try {
        var area = document.createElement('textarea');
        area.value = text;
        area.setAttribute('readonly', '');
        area.style.position = 'fixed';
        area.style.left = '-9999px';
        area.style.opacity = '0';
        document.body.appendChild(area);
        area.select();
        var copied = document.execCommand('copy');
        document.body.removeChild(area);
        if (copied) SendMessage(receiver, okMethod, okMsg);
        else SendMessage(receiver, errorMethod, errMsg);
      } catch (e) {
        SendMessage(receiver, errorMethod, errMsg);
      }
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(function() {
        SendMessage(receiver, okMethod, okMsg);
      }, function() {
        fallbackCopy();
      });
    } else {
      fallbackCopy();
    }
  }
});
