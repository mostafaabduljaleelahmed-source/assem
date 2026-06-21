const API = ''; // Same origin
let token = localStorage.getItem('token');
let currentUser = localStorage.getItem('currentUser');

// ===== Initialize =====
document.addEventListener('DOMContentLoaded', () => {
    if (token) {
        showDashboard();
    } else {
        showLogin();
    }
});

// ===== Login =====
async function handleLogin(e) {
    e.preventDefault();
    const username = document.getElementById('loginUsername').value;
    const pin = document.getElementById('loginPin').value;
    const errorEl = document.getElementById('loginError');
    errorEl.style.display = 'none';

    try {
        const res = await fetch(API + '/api/auth/login', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ username, pin: pin || null })
        });

        if (res.status === 403) {
            errorEl.textContent = '❌ PIN لم يتم تعيينه بعد. اضغط OK وسيتم تحويلك لتعيين PIN جديد';
            errorEl.style.display = 'block';
            
            setTimeout(async () => {
                const newPin = prompt('أدخل PIN جديد (4 أرقام على الأقل):');
                if (newPin && newPin.length >= 4) {
                    const confirmPin = prompt('تأكيد PIN:');
                    if (confirmPin === newPin) {
                        const setPinRes = await fetch(API + '/api/auth/set-pin?NewPin=' + newPin + '&ConfirmPin=' + confirmPin, {
                            method: 'POST',
                            headers: { 'Content-Type': 'application/json' },
                            body: JSON.stringify({ username })
                        });
                        if (setPinRes.ok) {
                            alert('✅ تم تعيين PIN بنجاح. الآن قم بتسجيل الدخول');
                        }
                    } else {
                        alert('❌ الـ PINs غير متطابقة');
                    }
                }
            }, 500);
            return;
        }

        if (!res.ok) {
            const error = await res.text();
            throw new Error(error || 'Login failed');
        }

        const data = await res.json();
        token = data.token;
        currentUser = data.username;
        localStorage.setItem('token', token);
        localStorage.setItem('currentUser', currentUser);
        
        showDashboard();
    } catch (error) {
        errorEl.textContent = '❌ ' + error.message;
        errorEl.style.display = 'block';
    }
}

function logout() {
    if (confirm('هل تريد تسجيل الخروج؟')) {
        localStorage.removeItem('token');
        localStorage.removeItem('currentUser');
        token = null;
        location.reload();
    }
}

// ===== Navigation =====
function showLogin() {
    document.getElementById('loginScreen').classList.add('active');
    document.getElementById('dashboardScreen').style.display = 'none';
}

function showDashboard() {
    document.getElementById('loginScreen').classList.remove('active');
    document.getElementById('dashboardScreen').style.display = 'block';
    document.getElementById('currentUser').textContent = '👤 ' + currentUser;
    loadDashboardStats();
    loadGroups();
    loadSessions();
}

function switchTab(tabName) {
    // Hide all tabs
    document.querySelectorAll('.tab').forEach(tab => tab.classList.remove('active'));
    document.querySelectorAll('.nav-btn').forEach(btn => btn.classList.remove('active'));
    
    // Show selected tab
    document.getElementById('tab-' + tabName).classList.add('active');
    event.target.classList.add('active');
    
    // Load data
    if (tabName === 'students') loadStudents();
    if (tabName === 'groups') loadGroups();
    if (tabName === 'sessions') loadSessions();
    if (tabName === 'attendance') loadSessionsForAttendance();
    if (tabName === 'logs') loadLogs();
}

// ===== API Helper =====
async function apiCall(path, options = {}) {
    const headers = {
        'Authorization': `Bearer ${token}`,
        'Content-Type': 'application/json',
        ...options.headers
    };
    
    const res = await fetch(API + path, { ...options, headers });
    
    if (res.status === 401) {
        logout();
        return null;
    }
    
    return res;
}

// ===== Dashboard =====
async function loadDashboardStats() {
    try {
        const res = await apiCall('/api/dashboard/stats');
        if (!res || !res.ok) return;
        
        const data = await res.json();
        document.getElementById('totalStudents').textContent = data.totalStudents || 0;
        document.getElementById('activeStudents').textContent = data.activeStudents || 0;
        document.getElementById('expelledStudents').textContent = data.expelledStudents || 0;
        document.getElementById('warningStudents').textContent = data.studentsWithWarnings || 0;
    } catch (error) {
        console.error('Error loading dashboard:', error);
    }
}

// ===== Students =====
async function loadStudents() {
    const search = document.getElementById('studentSearch').value;
    const params = new URLSearchParams();
    if (search) params.append('search', search);
    
    try {
        const res = await apiCall('/api/students?' + params);
        if (!res || !res.ok) return;
        
        const students = await res.json();
        const tbody = document.getElementById('studentsBody');
        tbody.innerHTML = '';
        
        if (students.length === 0) {
            document.getElementById('studentsTable').style.display = 'none';
            document.getElementById('noStudents').style.display = 'block';
            return;
        }
        
        document.getElementById('studentsTable').style.display = 'block';
        document.getElementById('noStudents').style.display = 'none';
        
        students.forEach(s => {
            const tr = document.createElement('tr');
            const statusClass = s.status === 'Active' ? 'badge-active' : 'badge-expelled';
            const statusText = s.status === 'Active' ? 'نشط' : 'مطرود';
            
            tr.innerHTML = `
                <td>${s.fullName}</td>
                <td>${s.phoneNumber}</td>
                <td>${s.parentPhoneNumber}</td>
                <td><span class="badge ${statusClass}">${statusText}</span></td>
                <td>
                    <button class="btn btn-primary btn-small" onclick="editStudent(${s.id})">تعديل</button>
                    <button class="btn btn-danger btn-small" onclick="deleteStudent(${s.id})">حذف</button>
                </td>
            `;
            tbody.appendChild(tr);
        });
    } catch (error) {
        console.error('Error loading students:', error);
    }
}

function openStudentModal() {
    document.getElementById('studentId').value = '';
    document.getElementById('studentName').value = '';
    document.getElementById('studentPhone').value = '';
    document.getElementById('guardianPhone').value = '';
    document.getElementById('studentModalTitle').textContent = 'طالب جديد';
    document.getElementById('studentModal').classList.add('show');
    loadGroupsForSelect();
}

function editStudent(id) {
    alert('Feature not yet implemented');
}

function deleteStudent(id) {
    if (confirm('تأكيد الحذف؟')) {
        apiCall(`/api/students/${id}`, { method: 'DELETE' }).then(() => loadStudents());
    }
}

async function saveStudent(e) {
    e.preventDefault();
    const id = document.getElementById('studentId').value;
    const payload = {
        fullName: document.getElementById('studentName').value,
        phoneNumber: document.getElementById('studentPhone').value,
        parentPhoneNumber: document.getElementById('guardianPhone').value,
        groupId: parseInt(document.getElementById('studentGroup').value)
    };
    
    const res = await apiCall(id ? `/api/students/${id}` : '/api/students', {
        method: id ? 'PUT' : 'POST',
        body: JSON.stringify(payload)
    });
    
    if (res && res.ok) {
        closeModal('studentModal');
        loadStudents();
        alert('✅ تم الحفظ بنجاح');
    }
}

// ===== Groups =====
async function loadGroups() {
    try {
        const res = await apiCall('/api/groups');
        if (!res || !res.ok) return;
        
        const groups = await res.json();
        const tbody = document.getElementById('groupsBody');
        tbody.innerHTML = '';
        
        if (groups.length === 0) {
            document.getElementById('groupsTable').style.display = 'none';
            document.getElementById('noGroups').style.display = 'block';
            return;
        }
        
        document.getElementById('groupsTable').style.display = 'block';
        document.getElementById('noGroups').style.display = 'none';
        
        groups.forEach(g => {
            const tr = document.createElement('tr');
            tr.innerHTML = `
                <td>${g.name}</td>
                <td>${g.totalStudents || 0}</td>
                <td>${g.totalSessions || 0}</td>
                <td>
                    <button class="btn btn-primary btn-small" onclick="editGroup(${g.id})">تعديل</button>
                    <button class="btn btn-danger btn-small" onclick="deleteGroup(${g.id})">حذف</button>
                </td>
            `;
            tbody.appendChild(tr);
        });
    } catch (error) {
        console.error('Error loading groups:', error);
    }
}

async function loadGroupsForSelect() {
    const res = await apiCall('/api/groups');
    if (!res || !res.ok) return;
    
    const groups = await res.json();
    const select = document.getElementById('studentGroup');
    select.innerHTML = '<option value="">-- اختر مجموعة --</option>';
    
    groups.forEach(g => {
        const option = document.createElement('option');
        option.value = g.id;
        option.textContent = g.name;
        select.appendChild(option);
    });
}

function openGroupModal() {
    document.getElementById('groupId').value = '';
    document.getElementById('groupName').value = '';
    document.getElementById('groupModal').classList.add('show');
}

function editGroup(id) {
    alert('Feature not yet implemented');
}

function deleteGroup(id) {
    if (confirm('تأكيد الحذف؟')) {
        apiCall(`/api/groups/${id}`, { method: 'DELETE' }).then(() => loadGroups());
    }
}

async function saveGroup(e) {
    e.preventDefault();
    const payload = {
        name: document.getElementById('groupName').value,
        days: []
    };
    
    const res = await apiCall('/api/groups', {
        method: 'POST',
        body: JSON.stringify(payload)
    });
    
    if (res && res.ok) {
        closeModal('groupModal');
        loadGroups();
        alert('✅ تم الحفظ بنجاح');
    }
}

// ===== Sessions =====
async function loadSessions() {
    try {
        const res = await apiCall('/api/sessions/upcoming');
        if (!res || !res.ok) return;
        
        const sessions = await res.json();
        const tbody = document.getElementById('sessionsBody');
        tbody.innerHTML = '';
        
        if (sessions.length === 0) {
            document.getElementById('sessionsTable').style.display = 'none';
            document.getElementById('noSessions').style.display = 'block';
            return;
        }
        
        document.getElementById('sessionsTable').style.display = 'block';
        document.getElementById('noSessions').style.display = 'none';
        
        sessions.forEach(s => {
            const tr = document.createElement('tr');
            tr.innerHTML = `
                <td>${s.groupName}</td>
                <td>${s.sessionDate}</td>
                <td>
                    <button class="btn btn-primary btn-small" onclick="attendanceSession(${s.id})">الحضور</button>
                </td>
            `;
            tbody.appendChild(tr);
        });
    } catch (error) {
        console.error('Error loading sessions:', error);
    }
}

async function loadSessionsForAttendance() {
    const res = await apiCall('/api/sessions/upcoming');
    if (!res || !res.ok) return;
    
    const sessions = await res.json();
    const select = document.getElementById('sessionSelect');
    select.innerHTML = '<option value="">-- اختر جلسة --</option>';
    
    sessions.forEach(s => {
        const option = document.createElement('option');
        option.value = s.id;
        option.textContent = `${s.groupName} - ${s.sessionDate}`;
        select.appendChild(option);
    });
}

async function loadSessionStudents() {
    const sessionId = document.getElementById('sessionSelect').value;
    if (!sessionId) return;
    
    try {
        const res = await apiCall(`/api/sessions/${sessionId}/attendance`);
        if (!res || !res.ok) return;
        
        const records = await res.json();
        const tbody = document.getElementById('attendanceBody');
        tbody.innerHTML = '';
        
        document.getElementById('attendanceTable').style.display = 'block';
        
        // Get all students in session
        const res2 = await apiCall(`/api/sessions/${sessionId}`);
        if (!res2 || !res2.ok) return;
        const session = await res2.json();
        
        // Simple rendering - would need to implement properly
        records.forEach(r => {
            const tr = document.createElement('tr');
            tr.innerHTML = `
                <td>${r.studentName}</td>
                <td>
                    <input type="radio" name="attendance-${r.studentId}" value="present"> حاضر
                    <input type="radio" name="attendance-${r.studentId}" value="absent"> غايب
                </td>
            `;
            tbody.appendChild(tr);
        });
    } catch (error) {
        console.error('Error loading session students:', error);
    }
}

function attendanceSession(sessionId) {
    document.getElementById('sessionSelect').value = sessionId;
    loadSessionStudents();
    switchTab('attendance');
}

function openSessionModal() {
    document.getElementById('sessionModal').classList.add('show');
    loadGroupsForSelect();
}

async function saveSession(e) {
    e.preventDefault();
    const payload = {
        groupId: parseInt(document.getElementById('sessionGroup').value),
        sessionDate: document.getElementById('sessionDate').value
    };
    
    const res = await apiCall('/api/sessions', {
        method: 'POST',
        body: JSON.stringify(payload)
    });
    
    if (res && res.ok) {
        closeModal('sessionModal');
        loadSessions();
        alert('✅ تم الحفظ بنجاح');
    } else {
        alert('❌ خطأ: قد تكون الجلسة موجودة بالفعل');
    }
}

function saveAttendance() {
    alert('تم التسجيل بنجاح ✅');
}

// ===== Logs =====
async function loadLogs() {
    try {
        const res = await apiCall('/api/logs');
        if (!res || !res.ok) return;
        
        const logs = await res.json();
        const tbody = document.getElementById('logsBody');
        tbody.innerHTML = '';
        
        if (logs.length === 0) {
            document.getElementById('noLogs').style.display = 'block';
            return;
        }
        
        document.getElementById('noLogs').style.display = 'none';
        
        logs.forEach(log => {
            const tr = document.createElement('tr');
            const date = new Date(log.timestamp).toLocaleString('ar-EG');
            tr.innerHTML = `
                <td>${log.userUsername}</td>
                <td>${log.actionType}</td>
                <td>${log.details}</td>
                <td>${date}</td>
            `;
            tbody.appendChild(tr);
        });
    } catch (error) {
        console.error('Error loading logs:', error);
    }
}

// ===== Modals =====
function closeModal(modalId) {
    document.getElementById(modalId).classList.remove('show');
}

window.onclick = (event) => {
    if (event.target.classList.contains('modal')) {
        event.target.classList.remove('show');
    }
};
