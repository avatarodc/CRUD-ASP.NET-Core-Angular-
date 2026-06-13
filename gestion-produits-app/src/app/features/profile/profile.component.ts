import { Component, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';
import { UserService } from '../../core/services/user.service';

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [ReactiveFormsModule],
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.css'
})
export class ProfileComponent implements OnInit {
  savingProfile  = signal(false);
  savingPassword = signal(false);
  profileMsg     = signal('');
  passwordMsg    = signal('');
  profileError   = signal('');
  passwordError  = signal('');

  profileForm = this.fb.group({
    firstName: ['', [Validators.required, Validators.minLength(2)]],
    lastName:  ['', [Validators.required, Validators.minLength(2)]]
  });

  passwordForm = this.fb.group({
    currentPassword: ['', Validators.required],
    newPassword:     ['', [Validators.required, Validators.minLength(6)]]
  });

  constructor(
    private fb: FormBuilder,
    public auth: AuthService,
    private userService: UserService
  ) {}

  ngOnInit() {
    const user = this.auth.currentUser();
    if (user) {
      this.profileForm.patchValue({ firstName: user.firstName, lastName: user.lastName });
    }
  }

  onSaveProfile() {
    if (this.profileForm.invalid) { this.profileForm.markAllAsTouched(); return; }
    this.savingProfile.set(true);
    this.profileMsg.set(''); this.profileError.set('');

    const { firstName, lastName } = this.profileForm.value;
    this.userService.updateMe({ firstName: firstName!, lastName: lastName! }).subscribe({
      next: user => {
        this.auth.updateLocalUser(user);
        this.savingProfile.set(false);
        this.profileMsg.set('Profil mis à jour avec succès');
      },
      error: (err: any) => {
        this.savingProfile.set(false);
        this.profileError.set(err.error?.message ?? 'Erreur lors de la mise à jour');
      }
    });
  }

  onChangePassword() {
    if (this.passwordForm.invalid) { this.passwordForm.markAllAsTouched(); return; }
    this.savingPassword.set(true);
    this.passwordMsg.set(''); this.passwordError.set('');

    const { currentPassword, newPassword } = this.passwordForm.value;
    this.userService.changePassword(currentPassword!, newPassword!).subscribe({
      next: () => {
        this.savingPassword.set(false);
        this.passwordMsg.set('Mot de passe modifié avec succès');
        this.passwordForm.reset();
      },
      error: (err: any) => {
        this.savingPassword.set(false);
        this.passwordError.set(err.error?.message ?? 'Erreur lors du changement de mot de passe');
      }
    });
  }

  isInvalid(form: any, field: string): boolean {
    const ctrl = form.get(field);
    return !!(ctrl?.invalid && ctrl?.touched);
  }
}
